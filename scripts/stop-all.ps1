<#
  Stops the local Organic Option servers started by start-all.ps1 (API, worker, Angular apps).
    powershell -ExecutionPolicy Bypass -File "D:\Web Application\Organic-Option\scripts\stop-all.ps1"
     -Docker   also stop the Keycloak, SeaweedFS, Mailpit and road router containers (PostgreSQL service is left running)
#>
param([switch]$Docker)

$root    = Split-Path -Parent $PSScriptRoot
$webRoot = Split-Path -Parent $root

# Servers listening on the known ports (API 5001/5002, apps 4201-4204), plus the worker process.
$ports = 5001, 5002, 4201, 4202, 4203, 4204
$ids = Get-NetTCPConnection -State Listen -ErrorAction SilentlyContinue |
  Where-Object { $ports -contains $_.LocalPort } | Select-Object -ExpandProperty OwningProcess -Unique
$ids += Get-CimInstance Win32_Process |
  Where-Object { $_.CommandLine -like '*OrganicOption.Worker*' -or $_.CommandLine -like '*OrganicOption.WebApi*' -or
                 ($_.CommandLine -like '*ng serve*' -and $_.CommandLine -like '*-app*') } |
  Select-Object -ExpandProperty ProcessId
foreach ($id in ($ids | Where-Object { $_ -and $_ -ne $PID } | Select-Object -Unique)) {
  $p = Get-Process -Id $id -ErrorAction SilentlyContinue
  if ($p) { Write-Host "stopping $($p.ProcessName) ($id)"; taskkill /PID $id /T /F *> $null }
}

if ($Docker) {
  Push-Location (Join-Path $webRoot 'keycloak'); docker compose stop; Pop-Location
  Push-Location (Join-Path $root 'infra\object-storage'); docker compose stop; Pop-Location
  Push-Location (Join-Path $root 'infra\mail'); docker compose stop; Pop-Location
  Push-Location (Join-Path $root 'infra\routing'); docker compose stop; Pop-Location
}
Write-Host 'stopped'
