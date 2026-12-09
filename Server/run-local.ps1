# Runs the backend on this computer without Docker (needs the .NET 8 SDK, or the one inside Unity).
#   powershell -ExecutionPolicy Bypass -File Server\run-local.ps1
# Reads Server\.env, starts the sketch recognizer (port 8081, local only) and the API on port 8000.
# Stop with Ctrl+C (the recognizer window is closed too).
param([string]$Dotnet = "")
$ErrorActionPreference = "Stop"
$here = $PSScriptRoot
$root = Split-Path $here -Parent

if (-not $Dotnet) {
    $cmd = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($cmd) { $Dotnet = $cmd.Source }
    else {
        $unity = Get-ChildItem "C:\Program Files\Unity\Hub\Editor\*\Editor\Data\DotNetSdk\dotnet.exe" -ErrorAction SilentlyContinue | Select-Object -Last 1
        if ($unity) { $Dotnet = $unity.FullName } else { throw "Không tìm thấy dotnet. Cài .NET 8 SDK hoặc dùng Docker." }
    }
}

$envFile = Join-Path $here ".env"
if (-not (Test-Path $envFile)) { throw "Chưa có Server\.env – copy Server\.env.example thành .env rồi điền giá trị." }
foreach ($line in Get-Content $envFile -Encoding UTF8) {
    if ($line -match '^\s*([A-Z_][A-Z0-9_]*)\s*=\s*(.*)\s*$') { [Environment]::SetEnvironmentVariable($Matches[1], $Matches[2].Trim(), "Process") }
}
if (-not $env:KI_TOKEN_SECRET -or $env:KI_TOKEN_SECRET.Length -lt 32 -or $env:KI_TOKEN_SECRET -like "replace-*") { throw "KI_TOKEN_SECRET trong Server\.env cần ít nhất 32 ký tự ngẫu nhiên." }
$env:KI_DATA_DIR = Join-Path $here "localdata"
$env:KI_RECOGNIZER_URL = "http://localhost:8081"
$env:KI_MODEL_DIR = Join-Path $root "ML\model"

Write-Host "Build..."
& $Dotnet build (Join-Path $here "Recognizer\Recognizer.csproj") -c Release --nologo -v q | Out-Null
& $Dotnet build (Join-Path $here "ProgressApi\ProgressApi.csproj") -c Release --nologo -v q | Out-Null
if ($LASTEXITCODE -ne 0) { throw "Build lỗi." }

$recognizer = Start-Process -FilePath $Dotnet -ArgumentList "`"$here\Recognizer\bin\Release\net8.0\Recognizer.dll`" --urls http://localhost:8081" -PassThru -WindowStyle Minimized
try {
    Write-Host "API: http://localhost:8000   Swagger: http://localhost:8000/docs   (Ctrl+C để dừng)"
    $env:ASPNETCORE_URLS = "http://0.0.0.0:8000"
    & $Dotnet (Join-Path $here "ProgressApi\bin\Release\net8.0\ProgressApi.dll")
}
finally { if (-not $recognizer.HasExited) { Stop-Process -Id $recognizer.Id } }
