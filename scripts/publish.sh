#!/usr/bin/env bash
# Publishes a Release build to a "SuperTransp" folder on the Desktop, ready to copy to IIS.
# An existing folder with that name is replaced, but only once the build has succeeded.
# Raises <Version> in SuperTransp.csproj by one on every successful publish: 1.0.1 ... 1.0.9, 1.1.0.
# Usage: scripts/publish.sh   (Windows equivalent: scripts/publish.ps1)
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
project="$root/SuperTransp/SuperTransp.csproj"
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

# Each part goes from 0 to 9: after 1.0.9 comes 1.1.0, and after 1.9.9, 2.0.0
current="$(sed -n 's/.*<Version>\([0-9]*\.[0-9]\.[0-9]\)<\/Version>.*/\1/p' "$project")"
if [ -z "$current" ]; then
  echo "ERROR: no se encontró una versión válida (por ejemplo 1.0.1) en <Version> de $project." >&2
  exit 1
fi
number=$((10#${current//./} + 1))
version="$((number / 100)).$((number / 10 % 10)).$((number % 10))"

echo "Publicando SuperTransp v $version (Release)..."
rm -rf "$tmp"
# UseAppHost=false: no OS-specific executable; IIS starts the app with "dotnet SuperTransp.dll"
if ! dotnet publish "$project" -c Release -o "$tmp" -p:Version="$version" \
    -p:UseAppHost=false -p:GenerateFullPaths=true -clp:ErrorsOnly; then
  rm -rf "$tmp"
  echo "ERROR: la publicación falló. Si había una carpeta anterior, no se modificó." >&2
  exit 1
fi

# This machine's settings must never overwrite the production ones
rm -f "$tmp/appsettings.json"

rm -rf "$out"
mv "$tmp" "$out"

# Saved only now, so a failed publish doesn't use up a number
sed "s/<Version>$current</<Version>$version</" "$project" > "$project.tmp"
cat "$project.tmp" > "$project"
rm -f "$project.tmp"

echo
echo "Publicación lista: $out (v $version)"
echo "No incluye appsettings.json: conserva el que ya está en el servidor."
