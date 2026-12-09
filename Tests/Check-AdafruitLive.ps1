# Live check against YOUR Adafruit IO account (run after filling Server\.env and starting the backend).
# It creates no fake numbers: it mirrors the real progress of one game account and reads it back.
#   1. Play a stage in the game while signed in (Hồ sơ) so the account has progress.
#   2. powershell -ExecutionPolicy Bypass -File Tests\Check-AdafruitLive.ps1 -Username be_an -Password ******
# Uses only the backend (http://localhost:8000); the Adafruit IO key never leaves the server.
param([Parameter(Mandatory = $true)][string]$Username, [Parameter(Mandatory = $true)][string]$Password, [string]$BaseUrl = "http://localhost:8000")
$ErrorActionPreference = "Stop"
$fail = 0; $pass = 0
function Check($name, $ok, $detail = "") { if ($ok) { $script:pass++; Write-Host "PASS  $name" } else { $script:fail++; Write-Host "FAIL  $name  $detail" } }
function Call($method, $path, $body = $null, $token = $null) {
    $h = @{}; if ($token) { $h["Authorization"] = "Bearer $token" }
    $a = @{ Uri = $BaseUrl + $path; Method = $method; Headers = $h; UseBasicParsing = $true; TimeoutSec = 20 }
    if ($body -ne $null) { $a["Body"] = [System.Text.Encoding]::UTF8.GetBytes(($body | ConvertTo-Json -Compress)); $a["ContentType"] = "application/json; charset=utf-8" }
    try { $r = Invoke-WebRequest @a; return @{ status = [int]$r.StatusCode; body = ($r.Content | ConvertFrom-Json); text = $r.Content } }
    catch [System.Net.WebException] {
        $resp = $_.Exception.Response; if ($resp -eq $null) { return @{ status = 0; body = $null; text = "" } }
        $t = (New-Object System.IO.StreamReader($resp.GetResponseStream())).ReadToEnd(); $p = $null; try { $p = $t | ConvertFrom-Json } catch {}
        return @{ status = [int]$resp.StatusCode; body = $p; text = $t }
    }
}

$st = Call GET "/api/cloud/status"
Check "backend reachable at $BaseUrl" ($st.status -eq 200) "Chạy backend trước (docker compose up -d hoặc Server\run-local.ps1)."
if ($st.status -ne 200) { exit 1 }
$a = $st.body.adafruit
Write-Host "      Adafruit IO: $($a.state) – $($a.message)"
Check "Adafruit IO connected, group + 10 feeds ready" ($a.state -eq "connected" -and $a.feedsReady)
$login = Call POST "/api/auth/login" @{ username = $Username; password = $Password }
Check "game account login" ($login.status -eq 200) $login.text
if ($login.status -ne 200 -or $a.state -ne "connected") { Write-Host "$pass passed, $fail failed"; exit ($fail) }
$token = $login.body.token
$stats = (Call GET "/api/stats" $null $token).body.player
Write-Host ("      Server (SQLite): XP {0}, level {1}, gold {2}, stages {3}, stars {4}, correct {5}, wrong {6}" -f $stats.xp, $stats.level, $stats.gold, $stats.completedLevels, $stats.totalStars, $stats.correct, $stats.wrong)
$push = Call POST "/api/cloud/sync" $null $token
Check "POST /api/cloud/sync accepted" ($push.status -eq 200 -and $push.body.queued) $push.text
$match = $false; $cloud = $null
for ($i = 0; $i -lt 18 -and -not $match; $i++) {
    Start-Sleep -Seconds 5
    $cloud = Call GET "/api/cloud/progress" $null $token
    if ($cloud.status -eq 200) {
        $f = $cloud.body.feeds
        $match = ($f."player-xp".value -eq "$($stats.xp)") -and ($f."player-gold".value -eq "$($stats.gold)") -and ($f."correct-answers".value -eq "$($stats.correct)") -and ($f."total-stars".value -eq "$($stats.totalStars)")
    }
}
Check "values read back from Adafruit IO match the server" $match $cloud.text
if ($cloud.status -eq 200) {
    foreach ($p in $cloud.body.feeds.PSObject.Properties) { if ($p.Name -ne "player-progress") { Write-Host ("      {0,-17} = {1}" -f $p.Name, $p.Value.value) } }
}
Write-Host ""
Write-Host "$pass passed, $fail failed  (live Adafruit IO). Mở Dashboard trên io.adafruit.com để xem số liệu."
exit $fail
