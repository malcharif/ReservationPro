#!/usr/bin/env bash
# Builds the offline IIS package (self-contained win-x64: .NET runtime and every library included).
# usage: deploy/build-offline-package.sh [output-dir]
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
out="${1:-$root/dist}"
version="$(date +%Y-%m-%d)-$(git -C "$root" rev-parse --short HEAD)"
name="ReservationPro-$version-win-x64-offline"
pkg="$out/$name"
rm -rf "$pkg" && mkdir -p "$pkg/sql"
dotnet publish "$root/ReservationPro/ReservationPro.csproj" -c Release -r win-x64 --self-contained true -o "$pkg/app"
# never ship real settings: the server keeps its own appsettings.json
mv "$pkg/app/appsettings.json" "$pkg/app/appsettings.TEMPLATE.json"
rm -f "$pkg/app/appsettings.Development.json"
rm -rf "$pkg/app/SKB_IO"
cp "$root"/docs/sql/*.sql "$pkg/sql/"
cp "$root/deploy/Deploy-ReservationPro.ps1" "$root/deploy/DEPLOY-AR.md" "$root/docs/DECISIONS-IMPORT-MATCHING.md" "$pkg/"
echo "$version" > "$pkg/VERSION.txt"
(cd "$pkg" && find . -type f ! -name SHA256SUMS.txt -print0 | sort -z | xargs -0 sha256sum > SHA256SUMS.txt)
(cd "$out" && rm -f "$name.zip" && zip -qr "$name.zip" "$name")
echo "$out/$name.zip"
