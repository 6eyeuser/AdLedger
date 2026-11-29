param(
    [switch]$SkipBuild
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

if (Test-Path ".env") {
    Get-Content ".env" | ForEach-Object {
        if ($_ -match '^\s*([A-Za-z_][A-Za-z0-9_]*)\s*=\s*(.*)\s*$') {
            $k = $matches[1]
            $v = $matches[2].Trim('"').Trim("'")
            [Environment]::SetEnvironmentVariable($k, $v, "Process")
        }
    }
}
$env:ANALYTICS_URL = "http://127.0.0.1:8000"

if (-not $SkipBuild) {
    Write-Host "Building .NET projects with -warnaserror..." -ForegroundColor Cyan
    .\.dotnet\dotnet build src\AdLedger.Api\AdLedger.Api.csproj -warnaserror
    .\.dotnet\dotnet build src\AdLedger.Worker\AdLedger.Worker.csproj -warnaserror
}

function Ensure-PortProcess {
    param([int]$Port, [string]$Title, [string]$WorkingDir, [string]$Command)
    $tcp = Test-NetConnection -ComputerName 127.0.0.1 -Port $Port -WarningAction SilentlyContinue
    if ($tcp.TcpTestSucceeded) {
        Write-Host "$Title already listening on :$Port" -ForegroundColor Yellow
        return
    }
    Start-Process powershell -ArgumentList "-NoExit", "-Command", "Set-Location '$WorkingDir'; `$Host.UI.RawUI.WindowTitle='$Title'; `$env:ANALYTICS_URL='http://127.0.0.1:8000'; $Command" | Out-Null
    for ($i = 0; $i -lt 25; $i++) {
        Start-Sleep -Seconds 1
        if ((Test-NetConnection -ComputerName 127.0.0.1 -Port $Port -WarningAction SilentlyContinue).TcpTestSucceeded) {
            Write-Host "$Title ready on :$Port" -ForegroundColor Green
            return
        }
    }
    throw "$Title did not start listening on :$Port within 25s."
}

$venvPy = Join-Path $root "analytics\.venv\Scripts\python.exe"
if (-not (Test-Path $venvPy)) { $venvPy = "python" }

Ensure-PortProcess -Port 8000 -Title "1-Analytics" -WorkingDir (Join-Path $root "analytics") -Command "& '$venvPy' -m uvicorn main:app --host 127.0.0.1 --port 8000"
Ensure-PortProcess -Port 8080 -Title "2-Api" -WorkingDir $root -Command "& '.\.dotnet\dotnet' run --no-build --project src\AdLedger.Api --urls http://127.0.0.1:8080"
Ensure-PortProcess -Port 5173 -Title "3-Web" -WorkingDir (Join-Path $root "web") -Command "npm run dev -- --host 127.0.0.1 --port 5173"

$workerRunning = Get-CimInstance Win32_Process -ErrorAction SilentlyContinue | Where-Object { $_.CommandLine -like "*AdLedger.Worker*" }
if (-not $workerRunning) {
    Start-Process powershell -ArgumentList "-NoExit", "-Command", "Set-Location '$root'; `$Host.UI.RawUI.WindowTitle='4-Worker'; & '.\.dotnet\dotnet' run --no-build --project src\AdLedger.Worker" | Out-Null
    Write-Host "Started 4-Worker" -ForegroundColor Green
} else {
    Write-Host "4-Worker already running" -ForegroundColor Yellow
}

Write-Host "Running smoke-check.ps1..." -ForegroundColor Cyan
& (Join-Path $root "smoke-check.ps1")
