# Local stand-in for io.adafruit.com, used ONLY by Check-CloudApi.ps1 to exercise every code path
# (success, 429 rate limit, 500 errors, wrong key) without touching a real account.
# Implements the parts of the REST API v2 the backend uses, with the free-plan rules:
# 10 feeds, 30 data points per minute (a group write that does not fit is refused whole with 429),
# 1 KB per value. Control routes: GET /mock/state, POST /mock/fail?code=429&n=1, POST /mock/reset.
param([int]$Port = 8099, [string]$User = "mockuser", [string]$Key = "mock-key-0123456789")
$ErrorActionPreference = "Stop"
$listener = New-Object System.Net.HttpListener
$listener.Prefixes.Add("http://localhost:$Port/")
$listener.Start()
Write-Host "Mock Adafruit IO on http://localhost:$Port (user $User)"

$state = @{ group = $null; feeds = [ordered]@{}; posts = 0; points = 0; refused = 0; window = New-Object System.Collections.ArrayList;
            dashboards = @{}; blocks = 0; failCode = 0; failLeft = 0; badKeyCalls = 0; batches = New-Object System.Collections.ArrayList }

function Reply($ctx, [int]$code, $obj) {
    $text = if ($obj -is [string]) { $obj } else { $obj | ConvertTo-Json -Depth 8 -Compress }
    $bytes = [System.Text.Encoding]::UTF8.GetBytes($text)
    $ctx.Response.StatusCode = $code
    $ctx.Response.ContentType = "application/json; charset=utf-8"
    $ctx.Response.OutputStream.Write($bytes, 0, $bytes.Length)
    $ctx.Response.Close()
}
function FeedJson($k) { $f = $state.feeds[$k]; @{ key = "$($state.group).$k"; name = $f.name; last_value = $f.value; updated_at = $f.updated; visibility = $f.visibility } }

while ($listener.IsListening) {
    $ctx = $listener.GetContext()
    try {
        $req = $ctx.Request
        $path = $req.Url.AbsolutePath.TrimEnd('/')
        $method = $req.HttpMethod
        $body = $null
        if ($req.HasEntityBody) { $reader = New-Object System.IO.StreamReader($req.InputStream, [System.Text.Encoding]::UTF8); $raw = $reader.ReadToEnd(); if ($raw) { $body = $raw | ConvertFrom-Json } }

        if ($path -eq "/mock/state") {
            Reply $ctx 200 @{ group = $state.group; feeds = @($state.feeds.Keys | % { FeedJson $_ }); posts = $state.posts; points = $state.points; refused = $state.refused;
                              dashboards = @($state.dashboards.Keys); blocks = $state.blocks; badKeyCalls = $state.badKeyCalls; batches = @($state.batches) }
            continue
        }
        if ($path -eq "/mock/fail") { $state.failCode = [int]$req.QueryString["code"]; $state.failLeft = [int]$req.QueryString["n"]; Reply $ctx 200 @{ ok = $true }; continue }
        if ($path -eq "/mock/reset") { $state.group = $null; $state.feeds = [ordered]@{}; $state.posts = 0; $state.points = 0; $state.refused = 0; $state.window.Clear(); $state.batches.Clear(); $state.dashboards = @{}; $state.blocks = 0; Reply $ctx 200 @{ ok = $true }; continue }
        if ($path -eq "/mock/stop") { Reply $ctx 200 @{ ok = $true }; break }

        if ($req.Headers["X-AIO-Key"] -ne $Key) { $state.badKeyCalls++; Reply $ctx 401 @{ error = "not authorized" }; continue }
        if ($path -eq "/api/v2/user") { Reply $ctx 200 @{ user = @{ id = 1; username = $User; name = "Mock" }; profile = @{}; throttle = @{} }; continue }

        $prefix = "/api/v2/$User"
        if (-not $path.StartsWith($prefix)) { Reply $ctx 404 @{ error = "not found" }; continue }
        $rest = $path.Substring($prefix.Length)

        if ($state.failLeft -gt 0 -and $rest -match "/data$") {
            $state.failLeft--
            if ($state.failCode -eq 429) { $state.refused++; Reply $ctx 429 @{ error = "data rate limit reached" } } else { Reply $ctx $state.failCode @{ error = "mock failure" } }
            continue
        }

        if ($rest -match "^/groups/([^/]+)$" -and $method -eq "GET") {
            if ($state.group -ne $Matches[1]) { Reply $ctx 404 @{ error = "not found" } } else { Reply $ctx 200 @{ key = $state.group; feeds = @($state.feeds.Keys | % { FeedJson $_ }) } }
            continue
        }
        if ($rest -eq "/groups" -and $method -eq "POST") { $state.group = $body.group.key; Reply $ctx 201 @{ key = $state.group; name = $body.group.name }; continue }
        if ($rest -match "^/feeds/([^/.]+)\.([^/]+)$" -and $method -eq "GET") {
            if ($state.group -eq $Matches[1] -and $state.feeds.Contains($Matches[2])) { Reply $ctx 200 (FeedJson $Matches[2]) } else { Reply $ctx 404 @{ error = "not found" } }
            continue
        }
        if ($rest -match "^/groups/([^/]+)/feeds$" -and $method -eq "POST") {
            if ($state.feeds.Count -ge 10) { Reply $ctx 422 @{ error = "feed limit reached" }; continue }
            $state.feeds[$body.feed.key] = @{ name = $body.feed.name; value = $null; updated = $null; visibility = $body.feed.visibility }
            Reply $ctx 201 (FeedJson $body.feed.key); continue
        }
        if ($rest -match "^/groups/([^/]+)/data$" -and $method -eq "POST") {
            $now = Get-Date
            while ($state.window.Count -gt 0 -and ($now - $state.window[0].at).TotalSeconds -ge 60) { $state.window.RemoveAt(0) }
            $used = 0; foreach ($w in $state.window) { $used += $w.n }
            $n = @($body.feeds).Count
            if ($used + $n -gt 30) { $state.refused++; Reply $ctx 429 @{ error = "data rate limit reached" }; continue }
            $tooBig = @($body.feeds | ? { [System.Text.Encoding]::UTF8.GetByteCount([string]$_.value) -gt 1024 }).Count
            if ($tooBig -gt 0) { Reply $ctx 422 @{ error = "value too large" }; continue }
            [void]$state.window.Add(@{ at = $now; n = $n })
            $keys = @()
            foreach ($f in $body.feeds) {
                if (-not $state.feeds.Contains($f.key)) { $state.feeds[$f.key] = @{ name = $f.key; visibility = "private" } }
                $state.feeds[$f.key].value = [string]$f.value
                $state.feeds[$f.key].updated = $now.ToUniversalTime().ToString("o")
                $keys += $f.key
            }
            $state.posts++; $state.points += $n
            [void]$state.batches.Add(($keys -join ","))
            Reply $ctx 200 "[]"; continue
        }
        if ($rest -match "^/dashboards/([^/]+)$" -and $method -eq "GET") { if ($state.dashboards.Contains($Matches[1])) { Reply $ctx 200 @{ key = $Matches[1] } } else { Reply $ctx 404 @{ error = "not found" } }; continue }
        if ($rest -eq "/dashboards" -and $method -eq "POST") { $state.dashboards[$body.dashboard.key] = $body.dashboard.name; Reply $ctx 201 @{ key = $body.dashboard.key }; continue }
        if ($rest -match "^/dashboards/([^/]+)/blocks$" -and $method -eq "POST") { $state.blocks++; Reply $ctx 201 @{ id = $state.blocks }; continue }
        Reply $ctx 404 @{ error = "not found: $method $rest" }
    } catch { try { Reply $ctx 500 @{ error = "$_" } } catch {} }
}
$listener.Stop()
