# Publishes a Release build to a "SuperTransp" folder on the Desktop, ready to copy to IIS.
# An existing folder with that name is replaced, but only once the build has succeeded.
# Raises <Version> in SuperTransp.csproj by one on every successful publish: 1.0.1 ... 1.0.9, 1.1.0.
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

# Each part goes from 0 to 9: after 1.0.9 comes 1.1.0, and after 1.9.9, 2.0.0
$projectText = [IO.File]::ReadAllText($project)
$match = [regex]::Match($projectText, '<Version>(\d+)\.(\d)\.(\d)</Version>')
if (-not $match.Success) {
    Write-Host "ERROR: no se encontró una versión válida (por ejemplo 1.0.1) en <Version> de $project." -ForegroundColor Red
    exit 1
}
$number = [int]($match.Groups[1].Value + $match.Groups[2].Value + $match.Groups[3].Value) + 1
$version = '{0}.{1}.{2}' -f [Math]::Floor($number / 100), ([Math]::Floor($number / 10) % 10), ($number % 10)

Write-Host "Publicando SuperTransp v $version (Release)..."
if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction Stop }
# UseAppHost=false: no OS-specific executable; IIS starts the app with "dotnet SuperTransp.dll"
dotnet publish $project -c Release -o $tmp "-p:Version=$version" '-p:UseAppHost=false' '-p:GenerateFullPaths=true' '-clp:ErrorsOnly'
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

# Saved only now, so a failed publish doesn't use up a number
$newText = $projectText.Replace($match.Value, "<Version>$version</Version>")
[IO.File]::WriteAllText($project, $newText, (New-Object Text.UTF8Encoding $false))

Write-Host ''
Write-Host "Publicación lista: $out (v $version)"
Write-Host 'No incluye appsettings.json: conserva el que ya está en el servidor.'
