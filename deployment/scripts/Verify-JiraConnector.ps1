#Requires -Version 5.1
<#
.SYNOPSIS
  Smoke-test a Raavi Jira issue connector against live Jira and Raavi APIs.

.PARAMETER RaaviBaseUrl
  API origin without tenant path (e.g. https://wiki.example.com).

.PARAMETER TenantSlug
  Workspace slug used in Host header / path routing.

.PARAMETER BearerToken
  Personal access token or session bearer for a tenant administrator.

.PARAMETER ConnectorId
  Guid of the Jira issue connector.

.PARAMETER JiraBaseUrl
  Jira site URL for optional direct ping (e.g. https://jira.example.com).
#>
param(
    [Parameter(Mandatory = $true)][string] $RaaviBaseUrl,
    [Parameter(Mandatory = $true)][string] $TenantSlug,
    [Parameter(Mandatory = $true)][string] $BearerToken,
    [Parameter(Mandatory = $true)][string] $ConnectorId,
    [string] $JiraBaseUrl = ''
)

$ErrorActionPreference = 'Stop'
$base = $RaaviBaseUrl.TrimEnd('/')
$headers = @{
    Authorization = "Bearer $BearerToken"
    Host            = "$TenantSlug.$($base -replace '^https?://','' -split '/' | Select-Object -First 1)"
}

function Invoke-Raavi($Method, $Path) {
    $uri = "$base/t/$TenantSlug/api/v1$Path"
    Invoke-RestMethod -Method $Method -Uri $uri -Headers $headers
}

Write-Host "Listing Jira projects via connector $ConnectorId ..."
$projects = Invoke-Raavi GET "/integrations/jira/connectors/$ConnectorId/projects"
if (-not $projects -or $projects.Count -lt 1) {
    throw "No projects returned from Raavi Jira connector."
}
Write-Host "OK: $($projects.Count) project(s)."

if ($JiraBaseUrl) {
    try {
        $ping = Invoke-WebRequest -Uri "$($JiraBaseUrl.TrimEnd('/'))/status" -UseBasicParsing -TimeoutSec 15
        Write-Host "Jira status endpoint: $($ping.StatusCode)"
    } catch {
        Write-Warning "Jira direct ping failed: $($_.Exception.Message)"
    }
}

Write-Host "Verification finished successfully."