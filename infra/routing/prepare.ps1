# Builds the road-routing graph for OSRM (live order tracking, rider navigation — BR-78).
# Data: OpenStreetMap, Bangladesh extract from Geofabrik (© OpenStreetMap contributors, ODbL — keep the map attribution).
# Steps: download (356 MB) -> keep only roads + turn restrictions (osmium) -> osrm-extract / partition / customize (MLD).
#
#   powershell -ExecutionPolicy Bypass -File infra/routing/prepare.ps1            # once, ~10-20 min; -Force rebuilds
#   cd infra/routing && docker compose up -d                                      # http://localhost:5005
#
# The car profile is used for motorbikes too. Refresh the data monthly with -Force (roads change).
param([string]$Profile = "car", [switch]$Force)
$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$data = Join-Path $here "data"
New-Item -ItemType Directory -Force $data | Out-Null
$osrm = "ghcr.io/project-osrm/osrm-backend:v5.27.1"
$pbf = Join-Path $data "bangladesh-latest.osm.pbf"
$roads = Join-Path $data "bangladesh-roads.osm.pbf"

if ($Force -or -not (Test-Path $pbf)) {
    Write-Host "Downloading the Bangladesh extract ..."
    curl.exe -L --fail -o $pbf https://download.geofabrik.de/asia/bangladesh-latest.osm.pbf
    if ($LASTEXITCODE -ne 0) { throw "download failed" }
}
if ($Force -or -not (Test-Path $roads)) {
    Write-Host "Keeping roads and turn restrictions only ..."
    docker run --rm -v "${data}:/data" debian:bookworm-slim sh -c "apt-get update -qq && apt-get install -y -qq osmium-tool >/dev/null && osmium tags-filter /data/bangladesh-latest.osm.pbf w/highway r/type=restriction -o /data/bangladesh-roads.osm.pbf --overwrite"
    if ($LASTEXITCODE -ne 0) { throw "osmium tags-filter failed" }
}
Write-Host "osrm-extract ($Profile) ..."
docker run --rm -v "${data}:/data" $osrm osrm-extract -p "/opt/$Profile.lua" /data/bangladesh-roads.osm.pbf
if ($LASTEXITCODE -ne 0) { throw "osrm-extract failed" }
docker run --rm -v "${data}:/data" $osrm osrm-partition /data/bangladesh-roads.osrm
if ($LASTEXITCODE -ne 0) { throw "osrm-partition failed" }
docker run --rm -v "${data}:/data" $osrm osrm-customize /data/bangladesh-roads.osrm
if ($LASTEXITCODE -ne 0) { throw "osrm-customize failed" }
Write-Host "Done. Start the router: cd infra/routing; docker compose up -d"
