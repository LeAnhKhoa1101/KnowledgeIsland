# Black-box checks of the shop economy on the running progress API (gold, purchases, item use, skins).
#   powershell -ExecutionPolicy Bypass -File .\Check-EconomyApi.ps1 [-BaseUrl http://localhost:8000]
# Creates a throw-away account. Prints PASS/FAIL per check; exit code = failures.
param([string]$BaseUrl = "http://localhost:8000")
$ErrorActionPreference = "Stop"
$fail = 0; $pass = 0
function Check($name, $ok, $detail = "") {
    if ($ok) { $script:pass++; Write-Host "PASS  $name" } else { $script:fail++; Write-Host "FAIL  $name  $detail" }
}
function Call($method, $path, $body = $null, $token = $null) {
    $headers = @{}
    if ($token) { $headers["Authorization"] = "Bearer $token" }
    $a = @{ Uri = ($BaseUrl + $path); Method = $method; Headers = $headers; UseBasicParsing = $true; TimeoutSec = 15 }
    if ($body -ne $null) {
        $a["Body"] = [System.Text.Encoding]::UTF8.GetBytes(($body | ConvertTo-Json -Depth 8 -Compress))
        $a["ContentType"] = "application/json; charset=utf-8"
    }
    try { $r = Invoke-WebRequest @a; return @{ status = [int]$r.StatusCode; body = ($r.Content | ConvertFrom-Json) } }
    catch [System.Net.WebException] { $resp = $_.Exception.Response; if ($resp -eq $null) { return @{ status = 0 } }; return @{ status = [int]$resp.StatusCode } }
}
function Op($key, $delta, $item = "", $cost = 0) { @{ id = [guid]::NewGuid().ToString(); key = $key; delta = $delta; item = $item; cost = $cost } }
function Count($state, $id) { $s = $state.items | Where-Object { $_.id -eq $id }; if ($s) { [int]$s.count } else { 0 } }
function Sync($ops, $snapshot = @{}) { Call POST "/api/sync" @{ deviceId = "shop-test"; ops = @($ops); snapshot = $snapshot } $script:token }

$suffix = -join ((97..122) | Get-Random -Count 6 | ForEach-Object { [char]$_ })
$r = Call POST "/api/auth/register" @{ username = "shop_$suffix"; password = "bimat123" }
Check "register" ($r.status -eq 200 -and $r.body.token) $r.status
$token = $r.body.token

$s = Sync @()
Check "server announces economy support" ($s.body.state.economy -ge 1) ($s.body.state | ConvertTo-Json -Compress)
Check "new account: 0 gold, explorer owned and worn" ($s.body.state.gold -eq 0 -and ($s.body.state.skins -contains "explorer") -and $s.body.state.equippedSkin -eq "explorer") ($s.body.state | ConvertTo-Json -Compress)

$earn = Op "gold" 30 "stage:0"
$first = Op "gold" 100 "first:stage_1"
$s = Sync @($earn, $first)
Check "earn: stage gold + first clear = 130" ($s.body.state.gold -eq 130 -and $s.body.state.goldEarned -eq 130) $s.body.state.gold
$s = Sync @($earn, $first)
Check "retry of the same ops does not pay twice" ($s.body.state.gold -eq 130 -and $s.body.duplicates -eq 2) ($s.body | ConvertTo-Json -Compress)
$again = Op "gold" 100 "first:stage_1"
$s = Sync @($again)
Check "first-time reward with a new op id is still paid once" ($s.body.state.gold -eq 130 -and ($s.body.state.claimed -contains "first:stage_1")) ($s.body.state | ConvertTo-Json -Compress)
$huge = Op "gold" 50000 "cheat"
$s = Sync @($huge)
Check "oversized gold op rejected" ($s.body.state.gold -eq 130 -and ($s.body.rejected -contains $huge.id)) ($s.body | ConvertTo-Json -Compress)

$buy = Op "buy" 2 "book" 120
$s = Sync @($buy)
Check "buy 2 books (120) -> 10 gold, 2 books" ($s.body.state.gold -eq 10 -and (Count $s.body.state "book") -eq 2) ($s.body.state | ConvertTo-Json -Compress)
$s = Sync @($buy)
Check "retried purchase is charged once" ($s.body.state.gold -eq 10 -and (Count $s.body.state "book") -eq 2) ($s.body.state | ConvertTo-Json -Compress)
$poor = Op "buy" 1 "crystal" 150
$s = Sync @($poor)
Check "not enough gold -> rejected, nothing changes" (($s.body.rejected -contains $poor.id) -and $s.body.state.gold -eq 10 -and (Count $s.body.state "crystal") -eq 0) ($s.body | ConvertTo-Json -Compress)
$cheap = Op "buy" 1 "shield" 1
$s = Sync @((Op "gold" 200 "stage:1"), $cheap)
Check "wrong price (client says 1 gold for a shield) -> rejected" (($s.body.rejected -contains $cheap.id) -and $s.body.state.gold -eq 210 -and (Count $s.body.state "shield") -eq 0) ($s.body | ConvertTo-Json -Compress)
$unknown = Op "buy" 1 "dragon_egg" 10
$s = Sync @($unknown)
Check "unknown item -> rejected" ($s.body.rejected -contains $unknown.id) ($s.body | ConvertTo-Json -Compress)
$six = Op "buy" 6 "book" 360
$s = Sync @($six)
Check "quantity above 5 -> rejected" ($s.body.rejected -contains $six.id) ($s.body | ConvertTo-Json -Compress)

$clock = Op "buy" 1 "clock" 50
$s = Sync @($clock)
Check "time clock is no longer sold -> rejected" (($s.body.rejected -contains $clock.id) -and (Count $s.body.state "clock") -eq 0) ($s.body | ConvertTo-Json -Compress)
$refund = Op "refund" 1 "clock" 50
$s = Sync @($refund)
Check "refund without clocks pays nothing" ($s.body.state.gold -eq 210) ($s.body | ConvertTo-Json -Compress)
$badRefund = Op "refund" 1 "shield" 80
$s = Sync @($badRefund)
Check "refund of an item still sold -> rejected" (($s.body.rejected -contains $badRefund.id) -and $s.body.state.gold -eq 210) ($s.body | ConvertTo-Json -Compress)

$use = Op "use" 1 "book"
$s = Sync @($use)
Check "use 1 book -> 1 left" ((Count $s.body.state "book") -eq 1) ($s.body.state | ConvertTo-Json -Compress)
$over = Op "use" 3 "book"
$s = Sync @($over)
Check "using more than owned -> rejected, count unchanged" (($s.body.rejected -contains $over.id) -and (Count $s.body.state "book") -eq 1) ($s.body | ConvertTo-Json -Compress)

$s = Sync @((Op "gold" 300 "stage:2"))
$skin = Op "buy" 1 "skin:forest_guard" 450
$s = Sync @($skin) @{ equippedSkin = "forest_guard" }
Check "buy skin forest_guard (450)" ((($s.body.state.skins) -contains "forest_guard") -and $s.body.state.gold -eq 60) ($s.body.state | ConvertTo-Json -Compress)
Check "equipped skin follows the device choice" ($s.body.state.equippedSkin -eq "forest_guard") $s.body.state.equippedSkin
$rebuy = Op "buy" 1 "skin:forest_guard" 450
$s = Sync @((Op "gold" 500 "stage:3"), $rebuy)
Check "buying an owned skin again -> rejected (no double charge)" (($s.body.rejected -contains $rebuy.id) -and $s.body.state.gold -eq 560) ($s.body | ConvertTo-Json -Compress)
$dragon = Op "buy" 1 "skin:dragon_warrior" 1500
$s = Sync @((Op "gold" 1000 "stage:4"), $dragon)
Check "dragon warrior locked before the final boss -> rejected" (($s.body.rejected -contains $dragon.id) -and -not (($s.body.state.skins) -contains "dragon_warrior")) ($s.body | ConvertTo-Json -Compress)
$s = Sync @() @{ equippedSkin = "captain" }
Check "cannot equip a skin that is not owned" ($s.body.state.equippedSkin -eq "forest_guard") $s.body.state.equippedSkin

$fresh = Call POST "/api/auth/login" @{ username = "shop_$suffix"; password = "bimat123" }
$p = Call GET "/api/progress" $null $fresh.body.token
Check "restore on another device: gold, items, skins" ($p.body.state.gold -eq 1560 -and (Count $p.body.state "book") -eq 1 -and ($p.body.state.skins -contains "forest_guard")) ($p.body.state | ConvertTo-Json -Compress)

Write-Host ""
Write-Host "$pass passed, $fail failed  (economy API $BaseUrl)"
exit $fail
