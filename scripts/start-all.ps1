<#
  Starts the whole local Organic Option stack with one command:
    PostgreSQL check -> Docker Desktop -> Keycloak + SeaweedFS + Mailpit + road router (docker compose) -> Web API + worker -> 4 Angular apps.

  powershell -ExecutionPolicy Bypass -File "D:\Web Application\Organic-Option\scripts\start-all.ps1"
     -SkipFrontend   only infrastructure + API + worker
     -SkipBackend    only the Angular apps
     -Hidden         run servers without windows; logs go to Organic-Option\logs\*.log

  Safe to run again: anything already running (port in use / worker process present) is left alone.
  Logins: D:\Web Application\LOCAL_LOGINS.md.  Stop: scripts\stop-all.ps1
#>
param([switch]$SkipFrontend, [switch]$SkipBackend, [switch]$Hidden)

$ErrorActionPreference = 'Stop'
$root      = Split-Path -Parent $PSScriptRoot             # ...\Organic-Option
$webRoot   = Split-Path -Parent $root                     # ...\Web Application
$backend   = Join-Path $root 'backend'
$frontend  = Join-Path $webRoot 'organic-option-web-apps'
$keycloak  = Join-Path $webRoot 'keycloak'
$storage   = Join-Path $root 'infra\object-storage'
$mail      = Join-Path $root 'infra\mail'
$routing   = Join-Path $root 'infra\routing'
$logs      = Join-Path $root 'logs'
New-Item -ItemType Directory -Force $logs | Out-Null

function Write-Step($text) { Write-Host "`n== $text" -ForegroundColor Green }
function Test-Port([int]$port) {
  # 'localhost' tries IPv6 (::1, where ng serve listens) and IPv4 (127.0.0.1).
  foreach ($address in '::1', '127.0.0.1') {
    $client = New-Object Net.Sockets.TcpClient($(if ($address -eq '::1') { 'InterNetworkV6' } else { 'InterNetwork' }))
    try { $client.Connect($address, $port); return $true } catch { } finally { $client.Close() }
  }
  return $false
}
function Wait-Until([scriptblock]$check, [string]$what, [int]$seconds = 180) {
  $deadline = (Get-Date).AddSeconds($seconds)
  while ((Get-Date) -lt $deadline) {
    if (& $check) { Write-Host "   ready: $what"; return $true }
    Start-Sleep -Seconds 2
  }
  Write-Warning "$what not ready after $seconds s"
  return $false
}
function Start-Server([string]$title, [string]$dir, [string]$command, [string]$log) {
  if ($Hidden) {
    $logFile = Join-Path $logs $log
    Start-Process -WindowStyle Hidden -FilePath 'powershell' -WorkingDirectory $dir `
      -ArgumentList '-NoProfile', '-Command', "$command *>&1 | Out-File -Encoding utf8 -FilePath '$logFile'" | Out-Null
    Write-Host "   started: $title (log: $logFile)"
  } else {
    Start-Process -FilePath 'powershell' -WorkingDirectory $dir `
      -ArgumentList '-NoExit', '-NoProfile', '-Command', "`$Host.UI.RawUI.WindowTitle = '$title'; $command" | Out-Null
    Write-Host "   started: $title (own window)"
  }
}

if (-not $SkipBackend) {
  Write-Step 'PostgreSQL'
  $pg = Get-Service -Name 'postgresql*' -ErrorAction SilentlyContinue | Select-Object -First 1
  if (-not $pg) { throw 'PostgreSQL service not found (expected postgresql-x64-18).' }
  if ($pg.Status -ne 'Running') {
    try { Start-Service $pg.Name; Write-Host "   started $($pg.Name)" }
    catch { throw "PostgreSQL ($($pg.Name)) is stopped and could not be started - run this script as administrator once, or start the service." }
  } else { Write-Host "   running: $($pg.Name)" }

  Write-Step 'Docker Desktop'
  # PowerShell 5.1 turns a native command's redirected stderr into a terminating error under 'Stop',
  # so the probe runs with 'SilentlyContinue' and only the exit code counts.
  function Test-Docker {
    $previous = $ErrorActionPreference; $ErrorActionPreference = 'SilentlyContinue'
    try { docker info *> $null; return ($LASTEXITCODE -eq 0) } catch { return $false } finally { $ErrorActionPreference = $previous }
  }
  if (-not (Test-Docker)) {
    $dockerExe = @("$env:LOCALAPPDATA\Programs\DockerDesktop\Docker Desktop.exe", "$env:ProgramFiles\Docker\Docker\Docker Desktop.exe") |
      Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $dockerExe) { throw 'Docker Desktop is not running and was not found.' }
    Start-Process $dockerExe | Out-Null
    $null = Wait-Until { Test-Docker } 'Docker engine' 240
  } else { Write-Host '   running' }

  Write-Step 'Keycloak (http://localhost:8180)'
  if (-not (Test-Path (Join-Path $keycloak 'realm\organic-option-realm.local.json'))) {
    Push-Location $keycloak; python realm/render_realm.py organic-option .env; Pop-Location
  }
  Push-Location $keycloak; docker compose up -d; Pop-Location
  $keycloakUp = Wait-Until { try { (Invoke-WebRequest -UseBasicParsing -TimeoutSec 3 'http://localhost:8180/realms/organic-option').StatusCode -eq 200 } catch { $false } } 'Keycloak realm organic-option' 240
  if (-not $keycloakUp -and -not (docker port organic-keycloak)) {
    Write-Warning ("Docker published no port for organic-keycloak. A host port is probably inside a range Windows reserved at boot " +
      "(netsh interface ipv4 show excludedportrange protocol=tcp). Change the port in the compose file, or run 'net stop winnat; net start winnat' as administrator.")
  }

  Write-Step 'Object storage SeaweedFS (http://localhost:8333)'
  Push-Location $storage; docker compose up -d; Pop-Location

  Write-Step 'E-mail catcher Mailpit (SMTP localhost:1025, inbox http://localhost:8025)'
  Push-Location $mail; docker compose up -d; Pop-Location

  # The road data is made once by infra/routing/prepare.ps1; without it the maps show a straight dashed line.
  if (Test-Path (Join-Path $routing 'data\bangladesh-roads.osrm.mldgr')) {
    Write-Step 'Road router OSRM (http://localhost:5005)'
    Push-Location $routing; docker compose up -d; Pop-Location
  }

  Write-Step 'Web API (https://localhost:5002/api) + worker'
  $apiUp = Test-Port 5002
  $workerUp = [bool](Get-CimInstance Win32_Process -Filter "Name='dotnet.exe' OR Name='OrganicOption.Worker.exe'" |
    Where-Object { $_.CommandLine -like '*OrganicOption.Worker*' })
  if (-not $apiUp -or -not $workerUp) {
    Push-Location $backend
    # Only what runs: the test projects are not needed to start the servers.
    foreach ($project in 'src/Api/OrganicOption.WebApi', 'src/Worker/OrganicOption.Worker') {
      dotnet build $project -v q -nologo
      if ($LASTEXITCODE -ne 0) { Pop-Location; throw "dotnet build of $project failed (if a server is still running, stop it first: scripts\stop-all.ps1)." }
    }
    Pop-Location
  }
  if ($apiUp) { Write-Host '   already running: Web API' }
  else { Start-Server 'Organic API :5002' $backend 'dotnet run --no-build --project src/Api/OrganicOption.WebApi' 'api.log' }
  # The API brings the database up to date while it starts, so the worker comes after it.
  $null = Wait-Until { Test-Port 5002 } 'Web API' 120
  if ($workerUp) { Write-Host '   already running: worker' }
  else { Start-Server 'Organic Worker' $backend 'dotnet run --no-build --project src/Worker/OrganicOption.Worker' 'worker.log' }
  # A worker with a wrong setting ends at once, so look whether it is really there.
  if (-not (Wait-Until { [bool](Get-Process OrganicOption.Worker -ErrorAction SilentlyContinue) } 'Worker' 20) -and $Hidden) {
    Get-Content (Join-Path $logs 'worker.log') -TotalCount 9 -ErrorAction SilentlyContinue | ForEach-Object { Write-Host "     $_" }
  }
}

if (-not $SkipFrontend) {
  Write-Step 'Angular apps'
  if (-not (Test-Path (Join-Path $frontend 'node_modules'))) { Push-Location $frontend; npm ci; Pop-Location }
  $apps = @(@{ Name = 'customer'; Port = 4201 }, @{ Name = 'farmer'; Port = 4202 }, @{ Name = 'rider'; Port = 4203 }, @{ Name = 'admin'; Port = 4204 })
  foreach ($app in $apps) {
    if (Test-Port $app.Port) { Write-Host "   already running: $($app.Name) :$($app.Port)"; continue }
    Start-Server "Organic $($app.Name) :$($app.Port)" $frontend "npm run start:$($app.Name)" "$($app.Name).log"
  }
  foreach ($app in $apps) { $port = $app.Port; $null = Wait-Until { Test-Port $port } "$($app.Name) app :$port" 240 }
}

Write-Step 'Ready'
Write-Host @"
   Customer  http://localhost:4201      Farmer  http://localhost:4202
   Rider     http://localhost:4203      Admin   http://localhost:4204
   API       https://localhost:5002/api (Swagger)
   Keycloak  http://localhost:8180/admin    S3  http://localhost:8333
   Mail inbox (Mailpit)  http://localhost:8025
   Logins    $webRoot\LOCAL_LOGINS.md
"@
