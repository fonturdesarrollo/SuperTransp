# Publishes a Release build to a "SuperTransp" folder on the Desktop, ready to copy to IIS.
# An existing folder with that name is replaced, but only once the build has succeeded.
# Usage: scripts\publish.ps1   (macOS equivalent: scripts/publish.sh)
# Keep this file saved as UTF-8 with BOM: Windows PowerShell 5.1 needs it to read the accents.

# Asks Windows for the path: the Desktop may be redirected to OneDrive
$desktop = [Environment]::GetFolderPath('Desktop')
if (-not $desktop) {
    Write-Host 'ERROR: no se encontró la carpeta del escritorio.' -ForegroundColor Red
    exit 1
}

$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'SuperTransp\SuperTransp.csproj'
$out = Join-Path $desktop 'SuperTransp'
$tmp = "$out.publish-tmp"

# The repository has the same name: never replace a folder that is a git checkout
if (Test-Path -LiteralPath (Join-Path $out '.git')) {
    Write-Host "ERROR: $out es un repositorio de git, no una publicación. Muévelo a otro lugar." -ForegroundColor Red
    exit 1
}

Write-Host 'Publicando SuperTransp (Release)...'
if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction Stop }
# UseAppHost=false: no OS-specific executable; IIS starts the app with "dotnet SuperTransp.dll"
dotnet publish $project -c Release -o $tmp '-p:UseAppHost=false' '-p:GenerateFullPaths=true' '-clp:ErrorsOnly'
if ($LASTEXITCODE -ne 0) {
    if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp -Recurse -Force }
    Write-Host 'ERROR: la publicación falló. Si había una carpeta anterior, no se modificó.' -ForegroundColor Red
    exit 1
}

# This machine's settings must never overwrite the production ones
$settings = Join-Path $tmp 'appsettings.json'
if (Test-Path -LiteralPath $settings) { Remove-Item -LiteralPath $settings -Force -ErrorAction Stop }

if (Test-Path -LiteralPath $out) { Remove-Item -LiteralPath $out -Recurse -Force -ErrorAction Stop }
Move-Item -LiteralPath $tmp -Destination $out -ErrorAction Stop

Write-Host ''
Write-Host "Publicación lista: $out"
Write-Host 'No incluye appsettings.json: conserva el que ya está en el servidor.'
