$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/../..").Path
$env:DOTNET_ROOT = Join-Path $root '.tools/dotnet'
$config = @(Get-ChildItem -LiteralPath "$env:USERPROFILE/Downloads" -Filter 'client_secret*438456051592-rrs57v395f3a1jqb016krpk5msaqb643*.json' -File)
if ($config.Count -ne 1) { throw 'Expected one BRNV Desktop OAuth client configuration in Downloads.' }
$env:BRNV_TEST_GOOGLE_CLIENT = $config[0].FullName
$env:BRNV_EXTENSION_OWNS_CHROME = '1'
Start-Process -FilePath "$root/artifacts/local-conflicts/Brnv.Desktop.exe"
