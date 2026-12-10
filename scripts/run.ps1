$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

if (-not (Test-Path "src/Cope.Api/wwwroot/index.html")) {
    Write-Host "Building the frontend..."
    npm --prefix src/Cope.Web install
    npm --prefix src/Cope.Web run build
}

Write-Host "Starting COPE on http://localhost:5199 ..."
dotnet run --project src/Cope.Api
