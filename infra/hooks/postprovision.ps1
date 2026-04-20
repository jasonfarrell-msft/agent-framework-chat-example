#!/usr/bin/env pwsh
# Updates the Container App's CORS to allow the App Service origin.
$ErrorActionPreference = 'Stop'

$rg          = $env:AZURE_RESOURCE_GROUP
$apiName     = $env:API_NAME
$webUrl      = $env:WEB_URL

if (-not $rg -or -not $apiName -or -not $webUrl) {
    Write-Host "Skipping CORS wiring (azd outputs not yet populated)."
    exit 0
}

Write-Host "Allowing CORS origin '$webUrl' on Container App '$apiName'..."
az containerapp ingress cors update `
    --name $apiName `
    --resource-group $rg `
    --allowed-origins $webUrl `
    --allowed-methods GET POST OPTIONS `
    --allowed-headers '*' `
    --max-age 3600 | Out-Null

Write-Host "Done."
