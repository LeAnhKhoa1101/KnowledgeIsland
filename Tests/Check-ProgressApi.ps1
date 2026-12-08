# Black-box checks of the running progress API (local process or Docker container).
#   powershell -ExecutionPolicy Bypass -File .\Check-ProgressApi.ps1 [-BaseUrl http://localhost:8080]
# Creates two throw-away accounts with random names. Prints PASS/FAIL per check; exit code = failures.
param([string]$BaseUrl = "http://localhost:8080")
$ErrorActionPreference = "Stop"
$fail = 0; $pass = 0
function Check($name, $ok, $detail = "") {
    if ($ok) { $script:pass++; Write-Host "PASS  $name" } else { $script:fail++; Write-Host "FAIL  $name  $detail" }
}
function Call($method, $path, $body = $null, $token = $null) {
    $headers = @{}
    if ($token) { $headers["Authorization"] = "Bearer $token" }
    $args2 = @{ Uri = ($BaseUrl + $path); Method = $method; Headers = $headers; UseBasicParsing = $true; TimeoutSec = 15 }
    if ($body -ne $null) {
        $args2["Body"] = [System.Text.Encoding]::UTF8.GetBytes(($body | ConvertTo-Json -Depth 8 -Compress))
        $args2["ContentType"] = "application/json; charset=utf-8"
    }
    try {
        $r = Invoke-WebRequest @args2
        return @{ status = [int]$r.StatusCode; body = ($r.Content | ConvertFrom-Json) }
    } catch [System.Net.WebException] {
        $resp = $_.Exception.Response
        if ($resp -eq $null) { return @{ status = 0; body = $null } }
        $reader = New-Object System.IO.StreamReader($resp.GetResponseStream())
        $text = $reader.ReadToEnd()
        $parsed = $null; try { $parsed = $text | ConvertFrom-Json } catch {}
        return @{ status = [int]$resp.StatusCode; body = $parsed }
    }
}

$suffix = -join ((97..122) | Get-Random -Count 6 | ForEach-Object { [char]$_ })
$userA = "test_a_$suffix"; $userB = "test_b_$suffix"; $pw = "bimat123"

$h = Call GET "/health"
Check "health 200" ($h.status -eq 200 -and $h.body.status -eq "ok") $h.status

$r = Call POST "/api/auth/register" @{ username = $userA; password = $pw; displayName = "Bé An" }
Check "register A" ($r.status -eq 200 -and $r.body.token) $r.status
$tokenA = $r.body.token
$r2 = Call POST "/api/auth/register" @{ username = $userA; password = $pw }
Check "register same name -> 409" ($r2.status -eq 409) $r2.status
$r3 = Call POST "/api/auth/register" @{ username = "X"; password = "1" }
Check "invalid username/password -> 400" ($r3.status -eq 400) $r3.status
$bad = Call POST "/api/auth/login" @{ username = $userA; password = "wrongpass" }
Check "wrong password -> 401" ($bad.status -eq 401) $bad.status

$noAuth = Call GET "/api/progress"
Check "progress without token -> 401" ($noAuth.status -eq 401) $noAuth.status
$forged = Call GET "/api/progress" $null ($tokenA.Substring(0, $tokenA.Length - 3) + "abc")
Check "forged token -> 401" ($forged.status -eq 401) $forged.status

# Device 1 plays: stage 1 won with 2 stars, 5 correct / 2 wrong, crocodile unlocked.
$op1 = [guid]::NewGuid().ToString(); $op2 = [guid]::NewGuid().ToString()
$sync1 = @{ deviceId = "device-1"; ops = @(@{ id = $op1; key = "correct"; delta = 5 }, @{ id = $op2; key = "wrong"; delta = 2 });
            snapshot = @{ stars = @(2,0,0,0,0,0); bestScore = @(700,0,0,0,0,0); checkpoints = @(4,0,0,0,0,0); creatures = @("crocodile"); badges = @("stage_1") } }
$s1 = Call POST "/api/sync" $sync1 $tokenA
Check "sync 1 accepted" ($s1.status -eq 200 -and $s1.body.state.correct -eq 5 -and $s1.body.state.wrong -eq 2 -and $s1.body.acknowledged.Count -eq 2) ($s1.body | ConvertTo-Json -Compress)
Check "unlockedStages = 2 after stage 1" ($s1.body.state.unlockedStages -eq 2) $s1.body.state.unlockedStages

# Same request again (e.g. the response was lost and the client retried): counters must not double.
$s1b = Call POST "/api/sync" $sync1 $tokenA
Check "retry is idempotent (no double count)" ($s1b.body.state.correct -eq 5 -and $s1b.body.duplicates -eq 2) ($s1b.body | ConvertTo-Json -Compress)

# Device 2 (offline earlier) has an older/lower snapshot and its own new answers.
$login2 = Call POST "/api/auth/login" @{ username = $userA; password = $pw }
$token2 = $login2.body.token
$op3 = [guid]::NewGuid().ToString()
$s2 = Call POST "/api/sync" @{ deviceId = "device-2"; ops = @(@{ id = $op3; key = "correct"; delta = 3 });
        snapshot = @{ stars = @(1,0,0,0,0,0); bestScore = @(900,0,0,0,0,0); checkpoints = @(0,0,0,0,0,0); creatures = @(); badges = @("museum_quiz") } } $token2
$st = $s2.body.state
Check "conflict: stars keep max (2), score keeps max (900)" ($st.stars[0] -eq 2 -and $st.bestScore[0] -eq 900) ($st | ConvertTo-Json -Compress)
Check "conflict: counters add across devices (5+3)" ($st.correct -eq 8) $st.correct
Check "conflict: badges union" (($st.badges -contains "stage_1") -and ($st.badges -contains "museum_quiz") -and ($st.creatures -contains "crocodile")) ($st | ConvertTo-Json -Compress)

# Restore on a new install: log in, download.
$fresh = Call POST "/api/auth/login" @{ username = $userA; password = $pw }
$restore = Call GET "/api/progress" $null $fresh.body.token
Check "restore on new install returns merged progress" ($restore.status -eq 200 -and $restore.body.state.stars[0] -eq 2 -and $restore.body.state.correct -eq 8) ($restore.body | ConvertTo-Json -Compress)

# Isolation: user B sees only their own (empty) data and cannot touch A's.
$rb = Call POST "/api/auth/register" @{ username = $userB; password = $pw }
$pb = Call GET "/api/progress" $null $rb.body.token
Check "user B sees empty progress" ($pb.status -eq 200 -and $pb.body.state.correct -eq 0 -and $pb.body.state.stars[0] -eq 0) ($pb.body | ConvertTo-Json -Compress)
$sb = Call POST "/api/sync" @{ deviceId = "b"; ops = @(@{ id = $op1; key = "correct"; delta = 5 }); snapshot = @{ stars = @(3,3,3,3,3,3) } } $rb.body.token
Check "same op id from another user is that user's own op" ($sb.body.state.correct -eq 5 -and $sb.body.duplicates -eq 0) ($sb.body | ConvertTo-Json -Compress)
$pa = Call GET "/api/progress" $null $tokenA
Check "user A unaffected by user B" ($pa.body.state.correct -eq 8 -and $pa.body.state.stars[1] -eq 0) ($pa.body | ConvertTo-Json -Compress)

$bogus = Call POST "/api/sync" @{ deviceId = "x"; ops = @(@{ id = [guid]::NewGuid().ToString(); key = "correct"; delta = 99999 }); snapshot = @{ stars = @(9,9,9,9,9,9); creatures = @("dragon") } } $tokenA
Check "out-of-range values rejected/clamped" ($bogus.body.state.correct -eq 8 -and $bogus.body.state.stars[2] -eq 3 -and -not ($bogus.body.state.creatures -contains "dragon")) ($bogus.body.state | ConvertTo-Json -Compress)

Write-Host ""
Write-Host "$pass passed, $fail failed  (API $BaseUrl)"
exit $fail
