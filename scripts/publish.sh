#!/usr/bin/env bash
# Publishes a Release build to a "SuperTransp" folder on the Desktop, ready to copy to IIS.
# An existing folder with that name is replaced, but only once the build has succeeded.
# Usage: scripts/publish.sh   (Windows equivalent: scripts/publish.ps1)
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
out="$HOME/Desktop/SuperTransp"
tmp="$out.publish-tmp"

# The repository has the same name: never replace a folder that is a git checkout
if [ -e "$out/.git" ]; then
  echo "ERROR: $out es un repositorio de git, no una publicación. Muévelo a otro lugar." >&2
  exit 1
fi

# On the Mac, .NET lives in ~/.dotnet, which is not on the default PATH
if [ -x "$HOME/.dotnet/dotnet" ]; then
  export DOTNET_ROOT="$HOME/.dotnet"
  export PATH="$HOME/.dotnet:$PATH"
fi

echo "Publicando SuperTransp (Release)..."
rm -rf "$tmp"
# UseAppHost=false: no OS-specific executable; IIS starts the app with "dotnet SuperTransp.dll"
if ! dotnet publish "$root/SuperTransp/SuperTransp.csproj" -c Release -o "$tmp" \
    -p:UseAppHost=false -p:GenerateFullPaths=true -clp:ErrorsOnly; then
  rm -rf "$tmp"
  echo "ERROR: la publicación falló. Si había una carpeta anterior, no se modificó." >&2
  exit 1
fi

# This machine's settings must never overwrite the production ones
rm -f "$tmp/appsettings.json"

rm -rf "$out"
mv "$tmp" "$out"

echo
echo "Publicación lista: $out"
echo "No incluye appsettings.json: conserva el que ya está en el servidor."
