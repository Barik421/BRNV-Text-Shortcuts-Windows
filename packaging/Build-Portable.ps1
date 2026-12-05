param([string]$Dotnet = 'dotnet')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Push-Location $root
try {
    [xml]$props = Get-Content 'Directory.Build.props'
    $version = [string]$props.Project.PropertyGroup.Version
    if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid release version.' }
    [xml]$manifest = Get-Content 'packaging/AppxManifest.xml.template'
    if ($manifest.Package.Identity.Version -ne "$version.0") { throw 'Package and application versions differ.' }
    & $Dotnet build BRNV.TextShortcuts.sln -c Release -m:1
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    & $Dotnet test BRNV.TextShortcuts.sln -c Release --no-build --logger trx
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
    $staging = Join-Path $root ('artifacts/package-' + [guid]::NewGuid().ToString('N'))
    & $Dotnet publish src/Brnv.Desktop -c Release -r win-x64 --self-contained true -o $staging -m:1
    if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }
    if (Test-Path -LiteralPath (Join-Path $staging 'ru')) { throw 'Russian runtime resources must not be distributed.' }
    Copy-Item README.md,PRIVACY.md,docs/RELEASE.md -Destination $staging
    $zip = Join-Path $root "artifacts/BRNV-Text-Shortcuts-$version-win-x64.zip"
    Compress-Archive -Path "$staging/*" -DestinationPath $zip -Force
    $hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    [IO.File]::WriteAllText("$zip.sha256", "$hash  $([IO.Path]::GetFileName($zip))`n")
    # Only remove the fresh staging directory owned by this invocation.
    $resolved = [IO.Path]::GetFullPath($staging)
    $allowed = [IO.Path]::GetFullPath((Join-Path $root 'artifacts')) + [IO.Path]::DirectorySeparatorChar
    if (!$resolved.StartsWith($allowed, [StringComparison]::OrdinalIgnoreCase) -or
        [IO.Path]::GetFileName($resolved) -notmatch '^package-[a-f0-9]{32}$') { throw 'Unexpected staging path.' }
    Remove-Item -LiteralPath $resolved -Recurse -Force
    Write-Output "Portable archive and SHA-256 created for $version. This is an unsigned preview, not a Store release."
} finally { Pop-Location }
