param(
    [Parameter(Mandatory)][string]$PackageName,
    [Parameter(Mandatory)][string]$Publisher,
    [Parameter(Mandatory)][string]$PublisherDisplayName,
    [string]$PublishDirectory = "$PSScriptRoot\..\artifacts\win-x64"
)
$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath "$PublishDirectory\Brnv.Desktop.exe")) { throw 'Publish the self-contained Windows application first.' }
$manifest = Get-Content -LiteralPath "$PSScriptRoot\AppxManifest.xml.template" -Raw
$manifest = $manifest.Replace('__PACKAGE_NAME__', [System.Security.SecurityElement]::Escape($PackageName)).Replace('__PUBLISHER__', [System.Security.SecurityElement]::Escape($Publisher)).Replace('__PUBLISHER_DISPLAY_NAME__', [System.Security.SecurityElement]::Escape($PublisherDisplayName))
Set-Content -LiteralPath "$PublishDirectory\AppxManifest.xml" -Value $manifest -Encoding utf8
Copy-Item -LiteralPath "$PSScriptRoot\Assets" -Destination $PublishDirectory -Recurse -Force
Write-Output 'Staged manifest and placeholder assets. Use Windows SDK MakeAppx and an authorized signing identity. No package was submitted or signed.'
