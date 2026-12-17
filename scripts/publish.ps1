# Publishes a Release build to a new timestamped folder on the Desktop, ready to copy to IIS.
# Usage: scripts\publish.ps1 [parent folder]   (macOS equivalent: scripts/publish.sh)
# Keep this file saved as UTF-8 with BOM: Windows PowerShell 5.1 needs it to read the accents.
param([string]$Parent = [Environment]::GetFolderPath('Desktop'))

$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'SuperTransp\SuperTransp.csproj'
$out = Join-Path $Parent ('SuperTransp-publish-' + (Get-Date -Format 'yyyy-MM-dd_HHmmss'))

Write-Host 'Publicando SuperTransp (Release)...'
# UseAppHost=false: no OS-specific executable; IIS starts the app with "dotnet SuperTransp.dll"
dotnet publish $project -c Release -o $out '-p:UseAppHost=false' '-p:GenerateFullPaths=true' '-clp:ErrorsOnly'
if ($LASTEXITCODE -ne 0) {
    if (Test-Path -LiteralPath $out) { Remove-Item -LiteralPath $out -Recurse -Force }
    Write-Host 'ERROR: la publicación falló. No se creó la carpeta.' -ForegroundColor Red
    exit 1
}

# This machine's settings must never overwrite the production ones
$settings = Join-Path $out 'appsettings.json'
if (Test-Path -LiteralPath $settings) { Remove-Item -LiteralPath $settings -Force -ErrorAction Stop }

Write-Host ''
Write-Host "Publicación lista: $out"
Write-Host 'No incluye appsettings.json: conserva el que ya está en el servidor.'
