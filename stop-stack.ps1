$ErrorActionPreference = "Stop"

foreach ($port in @(5173, 8080, 8000)) {
    $conns = Get-NetTCPConnection -LocalPort $port -ErrorAction SilentlyContinue
    if ($conns) {
        $pids = $conns | Where-Object { $_.OwningProcess -gt 0 } | Select-Object -ExpandProperty OwningProcess -Unique
        foreach ($procId in $pids) {
            Stop-Process -Id $procId -Force -ErrorAction SilentlyContinue
            Write-Host "Stopped PID $procId on port :$port" -ForegroundColor Yellow
        }
    }
}

Get-CimInstance Win32_Process -ErrorAction SilentlyContinue |
    Where-Object { $_.CommandLine -like "*AdLedger.Worker*" -or $_.CommandLine -like "*AdLedger.Api*" } |
    ForEach-Object {
        Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue
        Write-Host "Stopped .NET process PID $($_.ProcessId)" -ForegroundColor Yellow
    }

foreach ($tempFile in @("login.json", "cookies.txt", "attr.json", (Join-Path $env:TEMP "adledger-login.json"), (Join-Path $env:TEMP "adledger-assistant.json"), (Join-Path $env:TEMP "adledger-cookies.txt"))) {
    Remove-Item $tempFile -ErrorAction SilentlyContinue
}

Write-Host "AdLedger stack stopped and temp artifacts cleaned." -ForegroundColor Green
