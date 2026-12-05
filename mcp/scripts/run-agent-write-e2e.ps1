# Live agent-write E2E wrapper (Windows). Never pass PAT on the command line in shared shells — prefer env from a secrets store.
param(
    [string]$BaseUrl = $env:RAAVI_E2E_BASE_URL,
    [string]$AppUrl = $env:RAAVI_E2E_APP_URL,
    [string]$Scenario = $(if ($env:RAAVI_E2E_SCENARIO) { $env:RAAVI_E2E_SCENARIO } else { 'task' }),
    [string]$SpaceKey = $env:RAAVI_E2E_SPACE_KEY,
    [string]$PageId = $env:RAAVI_E2E_PAGE_ID
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$mcp = Join-Path $root 'mcp'

if (-not $BaseUrl) { $BaseUrl = 'http://localhost:5180' }
if (-not $env:RAAVI_E2E_PAT -and -not $env:RAAVI_VERIFY_PAT) {
    Write-Error 'Set RAAVI_E2E_PAT (Bearer PAT for a user who will approve in the browser).'
}

$env:RAAVI_E2E_BASE_URL = $BaseUrl.TrimEnd('/')
if ($AppUrl) { $env:RAAVI_E2E_APP_URL = $AppUrl.TrimEnd('/') }
$env:RAAVI_E2E_SCENARIO = $Scenario
if ($SpaceKey) { $env:RAAVI_E2E_SPACE_KEY = $SpaceKey }
if ($PageId) { $env:RAAVI_E2E_PAGE_ID = $PageId }

Write-Host "Scenario: $Scenario | API: $($env:RAAVI_E2E_BASE_URL)"
if ($env:RAAVI_E2E_APP_URL) {
    Write-Host "Approve at: $($env:RAAVI_E2E_APP_URL)/me/agent-approvals (same user as PAT)"
}
else {
    Write-Host 'Approve at: /me/agent-approvals on the SPA (same user as PAT)'
}

Push-Location $mcp
try {
    node (Join-Path $PSScriptRoot 'agent-write-e2e.mjs')
}
finally {
    Pop-Location
}