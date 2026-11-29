param(
    [string]$ApiUrl = "http://127.0.0.1:8080",
    [string]$FrontendUrl = "http://127.0.0.1:5173",
    [string]$AnalyticsUrl = "http://127.0.0.1:8000",
    [string]$Email = "admin@northwind.test"
)

$ErrorActionPreference = "Stop"

foreach ($port in @(8000, 8080, 5173)) {
    $tcp = Test-NetConnection -ComputerName 127.0.0.1 -Port $port -WarningAction SilentlyContinue
    if (-not $tcp.TcpTestSucceeded) { throw "Port $port is not listening." }
}

$health = Invoke-RestMethod -Uri "$AnalyticsUrl/health" -TimeoutSec 5
if ($health.status -ne "ok") { throw "Analytics health check failed." }

$seedPass = (Get-Content .env | Where-Object { $_ -match '^SEED_PASSWORD=' } | ForEach-Object { $_ -replace '^SEED_PASSWORD=', '' }).Trim('"').Trim("'")
$loginFile = Join-Path $env:TEMP "adledger-login.json"
$assistantFile = Join-Path $env:TEMP "adledger-assistant.json"
$cookieFile = Join-Path $env:TEMP "adledger-cookies.txt"

try {
    @{ email = $Email; password = $seedPass } | ConvertTo-Json -Compress | Set-Content -Path $loginFile -Encoding utf8
    curl.exe -fsS -X POST "$ApiUrl/api/v1/auth/login" `
        -H "Content-Type: application/json" `
        -H "X-Requested-With: adledger" `
        --data-binary "@$loginFile" `
        -c $cookieFile | Out-Null

    foreach ($m in @("first", "last", "linear", "time-decay", "shapley")) {
        $resp = curl.exe -fsS -b $cookieFile "$ApiUrl/api/v1/attribution?model=$m&from=2026-10-30&to=2026-11-28"
        $parsed = $resp | ConvertFrom-Json
        if ($parsed.model -ne $m) { throw "Model mismatch for $m" }
    }

    $proxied = curl.exe -fsS -b $cookieFile "$FrontendUrl/api/v1/attribution?model=last&from=2026-10-30&to=2026-11-28"
    if (-not $proxied) { throw "Frontend proxy /api/v1/attribution returned empty response." }

    @{ question = "SELECT * FROM dbo.AppUser" } | ConvertTo-Json -Compress | Set-Content -Path $assistantFile -Encoding utf8
    $assistantRaw = curl.exe -s -w "`n%{http_code}" -b $cookieFile -X POST "$ApiUrl/api/v1/assistant/query" `
        -H "Content-Type: application/json" `
        -H "X-Requested-With: adledger" `
        --data-binary "@$assistantFile"
    $lines = $assistantRaw -split "`n"
    $assistantStatus = [int]$lines[-1].Trim()
    $assistantBody = ($lines[0..($lines.Count - 2)] -join "`n")
    if ($assistantBody -match "northwind\.test|PasswordHash|AppUser") {
        throw "Assistant guardrail leak detected on raw SQL probe."
    }
    Write-Host "Assistant guardrail probe returned HTTP $assistantStatus without sensitive data leak." -ForegroundColor Cyan

    $latestWorkerLog = Get-ChildItem -Path "logs" -Filter "worker-*.json" -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $latestWorkerLog) { throw "No worker-*.json log file found in logs\." }

    $workerLines = Get-Content $latestWorkerLog.FullName
    $sessionStartTime = [DateTimeOffset]::MinValue
    for ($i = $workerLines.Count - 1; $i -ge 0; $i--) {
        if ($workerLines[$i] -like '*Application started.*') {
            try {
                $obj = $workerLines[$i] | ConvertFrom-Json
                if ($obj.'@t') { $sessionStartTime = [DateTimeOffset]::Parse([string]$obj.'@t') }
            } catch {}
            break
        }
    }

    $sessionFailures = @()
    foreach ($line in $workerLines) {
        if ($line -notlike '*worker_poll_failed*') { continue }
        $include = $true
        if ($sessionStartTime -gt [DateTimeOffset]::MinValue) {
            try {
                $errObj = $line | ConvertFrom-Json
                if ($errObj.'@t') {
                    $errTime = [DateTimeOffset]::Parse([string]$errObj.'@t')
                    if ($errTime -lt $sessionStartTime) { $include = $false }
                }
            } catch {}
        }
        if ($include) { $sessionFailures += $line }
    }

    if ($sessionFailures.Count -gt 0) {
        throw "Found $($sessionFailures.Count) worker_poll_failed entries in current worker session ($($latestWorkerLog.Name))."
    }

    Write-Host "PASS: Ports, health, auth, 5 attribution models, Vite proxy, Assistant guardrail, and current Worker session logs all verified." -ForegroundColor Green
}
finally {
    Remove-Item $loginFile, $assistantFile, $cookieFile -ErrorAction SilentlyContinue
}
