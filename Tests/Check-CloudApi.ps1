# End-to-end checks of the Adafruit IO mirror, Swagger, /api/cloud/* and /api/stats.
# Self-contained: starts MockAdafruitIO.ps1 (a local stand-in for io.adafruit.com), the recognizer and the
# backend (built Release DLLs) with a throw-away data folder, runs the checks, then stops everything.
#   powershell -ExecutionPolicy Bypass -File Tests\Check-CloudApi.ps1
# It never contacts the real Adafruit IO. For the real account use Tests\Check-AdafruitLive.ps1.
param([string]$Dotnet = "", [int]$ApiPort = 8010, [int]$MockPort = 8099, [int]$RecognizerPort = 8091)
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
if (-not $Dotnet) {
    $cmd = Get-Command dotnet -ErrorAction SilentlyContinue
    $Dotnet = if ($cmd) { $cmd.Source } else { (Get-ChildItem "C:\Program Files\Unity\Hub\Editor\*\Editor\Data\DotNetSdk\dotnet.exe" | Select-Object -Last 1).FullName }
}
$api = "$root\Server\ProgressApi\bin\Release\net8.0\ProgressApi.dll"
$rec = "$root\Server\Recognizer\bin\Release\net8.0\Recognizer.dll"
foreach ($f in $api, $rec) { if (-not (Test-Path $f)) { throw "Build first: dotnet build Server\ProgressApi -c Release; dotnet build Server\Recognizer -c Release ($f missing)" } }

$work = Join-Path ([System.IO.Path]::GetTempPath()) ("ki-cloud-" + [guid]::NewGuid().ToString("N").Substring(0, 8))
New-Item -ItemType Directory $work | Out-Null
$BaseUrl = "http://localhost:$ApiPort"; $Mock = "http://localhost:$MockPort"
$MockKey = "mock-key-" + [guid]::NewGuid().ToString("N")
$fail = 0; $pass = 0
function Check($name, $ok, $detail = "") { if ($ok) { $script:pass++; Write-Host "PASS  $name" } else { $script:fail++; Write-Host "FAIL  $name  $detail" } }

function Call($method, $url, $body = $null, $token = $null) {
    $headers = @{}
    if ($token) { $headers["Authorization"] = "Bearer $token" }
    $a = @{ Uri = $url; Method = $method; Headers = $headers; UseBasicParsing = $true; TimeoutSec = 20 }
    if ($body -ne $null) { $a["Body"] = [System.Text.Encoding]::UTF8.GetBytes(($body | ConvertTo-Json -Depth 8 -Compress)); $a["ContentType"] = "application/json; charset=utf-8" }
    try { $r = Invoke-WebRequest @a; $parsed = $null; try { $parsed = $r.Content | ConvertFrom-Json } catch {}; return @{ status = [int]$r.StatusCode; body = $parsed; text = $r.Content } }
    catch [System.Net.WebException] {
        $resp = $_.Exception.Response
        if ($resp -eq $null) { return @{ status = 0; body = $null; text = "" } }
        $text = (New-Object System.IO.StreamReader($resp.GetResponseStream())).ReadToEnd()
        $parsed = $null; try { $parsed = $text | ConvertFrom-Json } catch {}
        return @{ status = [int]$resp.StatusCode; body = $parsed; text = $text }
    }
}
function WaitFor([scriptblock]$cond, [int]$seconds = 15) { $end = (Get-Date).AddSeconds($seconds); while ((Get-Date) -lt $end) { if (& $cond) { return $true }; Start-Sleep -Milliseconds 400 }; return $false }
function MockState { (Call GET "$Mock/mock/state").body }
function FeedValue($key) { $f = @((MockState).feeds | ? { $_.key -eq "knowledge-island.$key" }); if ($f.Count) { $f[0].last_value } else { $null } }
function Status { (Call GET "$BaseUrl/api/cloud/status").body.adafruit }

$procs = @{}
function Start-Api([hashtable]$extra = @{}) {
    $env:KI_TOKEN_SECRET = "test-secret-" + ("x" * 40)
    $env:KI_DATA_DIR = "$work\data"
    $env:KI_RECOGNIZER_URL = "http://localhost:$RecognizerPort"
    $env:ASPNETCORE_URLS = $BaseUrl
    $env:ADAFRUIT_IO_USERNAME = "mockuser"; $env:ADAFRUIT_IO_KEY = $MockKey; $env:ADAFRUIT_IO_GROUP = "knowledge-island"
    $env:ADAFRUIT_IO_ENABLED = "true"; $env:ADAFRUIT_IO_PLAYER = ""; $env:ADAFRUIT_IO_BASE_URL = $Mock
    $env:ADAFRUIT_IO_MIN_INTERVAL_SECONDS = "3"; $env:ADAFRUIT_IO_RATE_LIMIT_PAUSE_SECONDS = "4"; $env:ADAFRUIT_IO_BACKOFF_SECONDS = "1"
    foreach ($k in $extra.Keys) { [Environment]::SetEnvironmentVariable($k, $extra[$k], "Process") }
    $n = $script:procs.Count
    $script:procs["api$n"] = Start-Process $Dotnet "`"$api`"" -PassThru -WindowStyle Hidden -RedirectStandardOutput "$work\api$n.log" -RedirectStandardError "$work\api$n.err"
    $script:currentApi = "api$n"
    [void](WaitFor { (Call GET "$BaseUrl/health").status -eq 200 } 30)
}
function Stop-Api { $p = $script:procs[$script:currentApi]; if ($p -and -not $p.HasExited) { Stop-Process -Id $p.Id -Force; $p.WaitForExit(5000) | Out-Null } }

try {
    $procs["mock"] = Start-Process powershell.exe "-NoProfile -ExecutionPolicy Bypass -File `"$PSScriptRoot\MockAdafruitIO.ps1`" -Port $MockPort -Key $MockKey" -PassThru -WindowStyle Hidden
    $env:KI_MODEL_DIR = "$root\ML\model"
    $procs["rec"] = Start-Process $Dotnet "`"$rec`" --urls http://localhost:$RecognizerPort" -PassThru -WindowStyle Hidden -RedirectStandardOutput "$work\rec.log" -RedirectStandardError "$work\rec.err"
    [void](WaitFor { (Call GET "$Mock/mock/state").status -eq 200 } 20)
    Start-Api

    # ---- backend, Swagger, connection
    $h = Call GET "$BaseUrl/health"
    Check "GET /health -> ok (with adafruit state)" ($h.status -eq 200 -and $h.body.status -eq "ok" -and $h.body.adafruit) $h.text
    $d = Call GET "$BaseUrl/docs/index.html"
    Check "Swagger UI at /docs" ($d.status -eq 200 -and $d.text -match "swagger") "status $($d.status)"
    $sw = Call GET "$BaseUrl/swagger/v1/swagger.json"
    Check "OpenAPI lists /api/cloud/status, /api/cloud/sync, /api/cloud/progress, /api/stats" ($sw.text -match "/api/cloud/status" -and $sw.text -match "/api/cloud/sync" -and $sw.text -match "/api/cloud/progress" -and $sw.text -match "/api/stats")
    Check "backend connects to Adafruit IO (state connected, feeds ready)" (WaitFor { $s = Status; $s.state -eq "connected" -and $s.feedsReady } 20) ((Call GET "$BaseUrl/api/cloud/status").text)
    $ms = MockState
    Check "group knowledge-island + exactly 10 feeds created" ($ms.group -eq "knowledge-island" -and @($ms.feeds).Count -eq 10) "group=$($ms.group) feeds=$(@($ms.feeds).Count)"
    Check "all feeds created private" (@($ms.feeds | ? { $_.visibility -ne "private" }).Count -eq 0)
    $st = Call GET "$BaseUrl/api/cloud/status"
    Check "/api/cloud/status never shows the key" (-not $st.text.Contains($MockKey) -and -not $st.text.Contains("mock-key"))

    # ---- mirror a player's progress
    $ua = "cl_" + [guid]::NewGuid().ToString("N").Substring(0, 10)
    $ra = Call POST "$BaseUrl/api/auth/register" @{ username = $ua; password = "secret123"; displayName = "A" }
    $ta = $ra.body.token
    $snap = @{ stars = @(3, 2, 0, 0, 0, 0); bestScore = @(0, 0, 0, 0, 0, 0); checkpoints = @(0, 0, 0, 0, 0, 0); creatures = @("crocodile"); badges = @() }
    $ops = @(@{ id = [guid]::NewGuid().ToString("N"); key = "correct"; delta = 7 }, @{ id = [guid]::NewGuid().ToString("N"); key = "wrong"; delta = 2 },
             @{ id = [guid]::NewGuid().ToString("N"); key = "ai_match"; delta = 3 }, @{ id = [guid]::NewGuid().ToString("N"); key = "ai_miss"; delta = 1 })
    $sync = Call POST "$BaseUrl/api/sync" @{ deviceId = "test"; snapshot = $snap; ops = $ops } $ta
    Check "game sync still answers immediately (200) with the merged state" ($sync.status -eq 200 -and $sync.body.state.correct -eq 7 -and $sync.body.state.aiMatch -eq 3)
    $arrived = WaitFor { (FeedValue "correct-answers") -eq "7" } 15
    Check "values reach Adafruit IO after the sync" $arrived ((MockState) | ConvertTo-Json -Depth 5 -Compress)
    Check "player-xp = 200, player-level = 1 (2 stages won)" ((FeedValue "player-xp") -eq "200" -and (FeedValue "player-level") -eq "1")
    Check "completed-levels = 2, total-stars = 5" ((FeedValue "completed-levels") -eq "2" -and (FeedValue "total-stars") -eq "5")
    Check "correct-answers = 7, wrong-answers = 2, player-gold = 0" ((FeedValue "wrong-answers") -eq "2" -and (FeedValue "player-gold") -eq "0")
    Check "ai-accuracy = 75 (3 matches, 1 miss)" ((FeedValue "ai-accuracy") -eq "75")
    $ss = FeedValue "sync-status"
    Check "sync-status = 'OK • P<id> • time'" ($ss -match "^OK • P\d+ • \d\d:\d\d:\d\d") $ss
    $pj = FeedValue "player-progress"
    $po = $pj | ConvertFrom-Json
    Check "player-progress: JSON v2 under 1 KB, no username/display name" ($po.v -eq 2 -and $po.xp -eq 200 -and [System.Text.Encoding]::UTF8.GetByteCount($pj) -lt 1024 -and -not $pj.Contains($ua)) $pj
    $postsAfterFirst = (MockState).posts

    # ---- coalescing and pacing
    for ($i = 0; $i -lt 3; $i++) { [void](Call POST "$BaseUrl/api/sync" @{ deviceId = "test"; snapshot = $snap; ops = @(@{ id = [guid]::NewGuid().ToString("N"); key = "correct"; delta = 1 }) } $ta) }
    [void](WaitFor { (FeedValue "correct-answers") -eq "10" } 15)
    Start-Sleep -Seconds 4
    $m = MockState
    Check "3 quick syncs -> 1 upload (coalesced, min interval respected)" (($m.posts - $postsAfterFirst) -eq 1 -and (FeedValue "correct-answers") -eq "10") "posts +$($m.posts - $postsAfterFirst)"
    $last = @($m.batches)[-1]
    Check "only changed feeds are sent (correct-answers, player-progress, sync-status)" ($last -match "correct-answers" -and $last -notmatch "player-xp" -and $last -notmatch "total-stars") $last
    $before = (MockState).posts
    [void](Call POST "$BaseUrl/api/sync" @{ deviceId = "test"; snapshot = $snap; ops = @() } $ta)
    Start-Sleep -Seconds 5
    Check "sync without changes -> nothing sent" ((MockState).posts -eq $before)
    $cs = Call POST "$BaseUrl/api/cloud/sync" $null $ta
    Check "POST /api/cloud/sync (Đồng bộ ngay) -> queued" ($cs.status -eq 200 -and $cs.body.queued -eq $true) $cs.text
    Check "forced sync sends the sync-status heartbeat" (WaitFor { (MockState).posts -gt $before } 10)
    Check "data points per minute stay under the limit (25 < 30)" ((Status).dataPointsLastMinute -le 25)

    # ---- rate limit and outages
    Start-Sleep -Seconds 3
    [void](Call POST "$Mock/mock/fail?code=429&n=1")
    [void](Call POST "$BaseUrl/api/sync" @{ deviceId = "test"; snapshot = $snap; ops = @(@{ id = [guid]::NewGuid().ToString("N"); key = "wrong"; delta = 1 }) } $ta)
    Check "429 from Adafruit IO -> state rate_limited, values kept" (WaitFor { (Status).state -eq "rate_limited" } 10) ((Call GET "$BaseUrl/api/cloud/status").text)
    Check "after the pause the values are sent (wrong-answers = 3)" (WaitFor { (FeedValue "wrong-answers") -eq "3" } 20)
    Start-Sleep -Seconds 3
    [void](Call POST "$Mock/mock/fail?code=500&n=2")
    [void](Call POST "$BaseUrl/api/sync" @{ deviceId = "test"; snapshot = $snap; ops = @(@{ id = [guid]::NewGuid().ToString("N"); key = "wrong"; delta = 1 }) } $ta)
    Check "2 server errors -> retried with backoff, then delivered (wrong-answers = 4)" (WaitFor { (FeedValue "wrong-answers") -eq "4" } 25) ((Call GET "$BaseUrl/api/cloud/status").text)
    Start-Sleep -Seconds 3
    [void](Call POST "$Mock/mock/fail?code=500&n=10")
    [void](Call POST "$BaseUrl/api/sync" @{ deviceId = "test"; snapshot = $snap; ops = @(@{ id = [guid]::NewGuid().ToString("N"); key = "wrong"; delta = 1 }) } $ta)
    Check "no endless retries: gives up after 5 attempts" (WaitFor { (Status).message -match "sau 5 lần thử" } 40) ((Call GET "$BaseUrl/api/cloud/status").text)
    [void](Call POST "$Mock/mock/fail?code=0&n=0")
    $g = Call GET "$BaseUrl/api/progress" $null $ta
    Check "game data is safe in SQLite during the outage (wrong = 5)" ($g.body.state.wrong -eq 5)

    # ---- reading back, privacy, statistics
    Start-Sleep -Seconds 3
    [void](Call POST "$BaseUrl/api/cloud/sync" $null $ta)
    [void](WaitFor { (FeedValue "wrong-answers") -eq "5" } 15)
    $cp = Call GET "$BaseUrl/api/cloud/progress" $null $ta
    Check "GET /api/cloud/progress returns this player's feeds" ($cp.status -eq 200 -and $cp.body.feeds."player-xp".value -eq "200") $cp.text
    $ub = "cl_" + [guid]::NewGuid().ToString("N").Substring(0, 10)
    $tb = (Call POST "$BaseUrl/api/auth/register" @{ username = $ub; password = "secret123" }).body.token
    $cpb = Call GET "$BaseUrl/api/cloud/progress" $null $tb
    Check "another player cannot read those feeds (404 cloud_not_yours)" ($cpb.status -eq 404 -and $cpb.body.error -eq "cloud_not_yours") $cpb.text
    Check "cloud routes need a login (401)" ((Call GET "$BaseUrl/api/cloud/progress").status -eq 401 -and (Call POST "$BaseUrl/api/cloud/sync").status -eq 401)
    $drawing = @{ canvasSize = 256; strokes = @(@{ x = @(40, 200, 200, 40, 40); y = @(60, 60, 200, 200, 60) }, @{ x = @(60, 180); y = @(130, 130) }) }
    $rz = Call POST "$BaseUrl/api/recognize" $drawing
    $stats = Call GET "$BaseUrl/api/stats" $null $ta
    Check "POST /api/recognize still works (CNN unchanged)" ($rz.status -eq 200 -and $rz.body.status) $rz.text
    Check "/api/stats: XP 200, level 1, 2 stages, 5 stars, AI match 75 %" ($stats.body.player.xp -eq 200 -and $stats.body.player.level -eq 1 -and $stats.body.player.completedLevels -eq 2 -and $stats.body.player.totalStars -eq 5 -and $stats.body.ai.playerMatchPercent -eq 75) $stats.text
    Check "/api/stats counts recognitions and time, keeps the test-set accuracy separate" ($stats.body.ai.server.requests -ge 1 -and $stats.body.ai.server.averageMs -gt 0 -and $stats.body.ai.modelTestAccuracyPercent -eq 94.4)

    # ---- restart: data kept, feeds not duplicated, player filter
    Stop-Api
    Start-Api @{ ADAFRUIT_IO_PLAYER = $ua }
    $g2 = Call GET "$BaseUrl/api/progress" $null $ta
    Check "after a backend restart the progress is still there" ($g2.status -eq 200 -and $g2.body.state.stars[0] -eq 3 -and $g2.body.state.correct -eq 10)
    Check "restart reconnects without creating feeds twice (still 10)" ((WaitFor { (Status).feedsReady } 20) -and @((MockState).feeds).Count -eq 10)
    $before = (MockState).posts
    [void](Call POST "$BaseUrl/api/sync" @{ deviceId = "b"; snapshot = @{ stars = @(1, 0, 0, 0, 0, 0) }; ops = @(@{ id = [guid]::NewGuid().ToString("N"); key = "correct"; delta = 5 }) } $tb)
    Start-Sleep -Seconds 5
    Check "ADAFRUIT_IO_PLAYER: other accounts are not mirrored" ((MockState).posts -eq $before -and (FeedValue "player-xp") -eq "200")
    $csb = Call POST "$BaseUrl/api/cloud/sync" $null $tb
    Check "…and are told so politely (queued=false)" ($csb.status -eq 200 -and $csb.body.queued -eq $false) $csb.text

    # ---- wrong key: the game keeps working
    Stop-Api
    Start-Api @{ ADAFRUIT_IO_KEY = "wrong-key" }
    Check "wrong key -> state auth_failed with a clear message" (WaitFor { (Status).state -eq "auth_failed" } 15) ((Call GET "$BaseUrl/api/cloud/status").text)
    $s3 = Call POST "$BaseUrl/api/sync" @{ deviceId = "test"; snapshot = $snap; ops = @(@{ id = [guid]::NewGuid().ToString("N"); key = "correct"; delta = 1 }) } $ta
    Check "…and game sync still works (200)" ($s3.status -eq 200 -and $s3.body.state.correct -eq 11)
    Stop-Api
    Start-Api @{ ADAFRUIT_IO_ENABLED = "false" }
    Check "ADAFRUIT_IO_ENABLED=false -> state disabled" ((Status).state -eq "disabled")
    Stop-Api

    $logs = (Get-ChildItem "$work\api*.log", "$work\api*.err" | % { Get-Content $_ -Raw }) -join "`n"
    Check "the key never appears in the backend logs" (-not $logs.Contains($MockKey) -and -not $logs.Contains("wrong-key"))
    Check "the logs show the uploads (for the report)" ($logs -match "Adafruit IO: published")
}
finally {
    foreach ($p in $procs.Values) { if ($p -and -not $p.HasExited) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue } }
    Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
}
Write-Host ""
Write-Host "$pass passed, $fail failed  (cloud mirror vs local mock Adafruit IO)"
exit $fail
