# Completes a partial New-ReleasePackage output (api/workers/migrator only) after a separate frontend build.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PackageDirectory,
    [Parameter(Mandatory)][string]$Version
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $PSScriptRoot))
$target = $PackageDirectory
if (-not (Test-Path (Join-Path $target 'api'))) { throw "Not a partial Raavi package: $target" }

Write-Host '== copy web'
Copy-Item -Recurse -LiteralPath (Join-Path $repo 'frontend/dist') -Destination (Join-Path $target 'web')
Copy-Item -LiteralPath (Join-Path $repo 'deployment/iis/web.config') -Destination (Join-Path $target 'web/web.config')
New-Item -ItemType Directory -Path (Join-Path $target 'web/help/fa') -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $repo 'docs/user-guide/fa/index.html') -Destination (Join-Path $target 'web/help/fa/index.html')
Copy-Item -Recurse -LiteralPath (Join-Path $repo 'docs/user-guide/fa/assets') -Destination (Join-Path $target 'web/help/fa/assets')

Write-Host '== copy collaboration, schema, defaults, docs, scripts'
$collab = Join-Path $target 'collaboration'
New-Item -ItemType Directory -Path $collab -Force | Out-Null
Copy-Item -Recurse -LiteralPath (Join-Path $repo 'collaboration/src') -Destination (Join-Path $collab 'src')
foreach ($f in @('package.json', 'package-lock.json', 'tsconfig.json')) { Copy-Item -LiteralPath (Join-Path $repo "collaboration/$f") -Destination $collab }
Copy-Item -Recurse -LiteralPath (Join-Path $repo 'schema') -Destination (Join-Path $target 'schema')
Copy-Item -Recurse -LiteralPath (Join-Path $repo 'sandbox-defaults') -Destination (Join-Path $target 'sandbox-defaults')
New-Item -ItemType Directory -Path (Join-Path $target 'docs') -Force | Out-Null
Copy-Item -Recurse -LiteralPath (Join-Path $repo 'docs/deployment') -Destination (Join-Path $target 'docs/deployment')
Copy-Item -LiteralPath (Join-Path $repo 'sandbox/README.md') -Destination (Join-Path $target 'docs/SANDBOX.md')
New-Item -ItemType Directory -Path (Join-Path $target 'scripts') -Force | Out-Null
Copy-Item -Recurse -LiteralPath (Join-Path $repo 'deployment/scripts/release') -Destination (Join-Path $target 'scripts/release')
Copy-Item -Recurse -LiteralPath (Join-Path $repo 'deployment/scripts/backup') -Destination (Join-Path $target 'scripts/backup')
Copy-Item -Recurse -LiteralPath (Join-Path $repo 'deployment/scripts/sql') -Destination (Join-Path $target 'scripts/sql')

$commit = ''
try { $commit = (git -C $repo rev-parse --short HEAD 2>$null) } catch { $commit = '' }
$files = Get-ChildItem -LiteralPath $target -Recurse -File | Sort-Object FullName | ForEach-Object {
    [pscustomobject]@{ path = $_.FullName.Substring($target.Length + 1).Replace('\', '/'); sha256 = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant() }
}
$manifest = [ordered]@{
    product = 'raavi'; version = $Version; commit = "$commit"; builtUtc = [DateTime]::UtcNow.ToString('o')
    frontendIncluded = $true
    appFolders = @(@('api', 'workers', 'migrator', 'web', 'collaboration', 'schema', 'sandbox-defaults', 'docs', 'scripts') | Where-Object { Test-Path -LiteralPath (Join-Path $target $_) })
    files = @($files)
}
$manifest | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $target 'release.json') -Encoding UTF8

$zip = "$target.zip"
if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
Compress-Archive -Path (Join-Path $target '*') -DestinationPath $zip
Write-Host "Package: $target"
Write-Host "Zip:     $zip ($([math]::Round((Get-Item $zip).Length / 1MB, 1)) MB, $(@($files).Count) files)"