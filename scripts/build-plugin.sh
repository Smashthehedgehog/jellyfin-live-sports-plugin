#!/usr/bin/env bash
# Builds artifacts/SportsCenter_<version>.zip, the folder to copy into Jellyfin's plugins directory.
# Needs the .NET 10 SDK, Node 22 and Python 3.
set -euo pipefail
cd "$(dirname "$0")/.."
version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props)
abi=$(sed -n 's:.*<JellyfinVersion>\(.*\)</JellyfinVersion>.*:\1:p' Directory.Build.props).0
name="SportsCenter_$version"

(cd frontend && npm ci --no-audit --no-fund && npm run build)
rm -rf artifacts/publish "artifacts/$name" "artifacts/$name.zip"
dotnet publish backend/SportsCenter.Jellyfin -c Release -o artifacts/publish
mkdir -p "artifacts/$name"
# Everything else in the publish folder is already part of Jellyfin.
cp artifacts/publish/{SportsCenter.Core,SportsCenter.Sources,SportsCenter.Jellyfin,HtmlAgilityPack}.dll "artifacts/$name/"
cat > "artifacts/$name/meta.json" <<JSON
{
  "guid": "6d1f3b0e-52a7-4f0c-9b7e-3c8a41d2e975",
  "name": "Sports Center",
  "description": "Live and upcoming games from the sources you choose, playable in any browser.",
  "overview": "Live sports dashboard",
  "owner": "Smashthehedgehog",
  "category": "Live TV",
  "version": "$version",
  "targetAbi": "$abi",
  "timestamp": "$(date -u +%Y-%m-%dT%H:%M:%SZ)",
  "status": "Active",
  "autoUpdate": false,
  "assemblies": []
}
JSON
(cd artifacts && python3 -m zipfile -c "$name.zip" "$name/")
rm -rf artifacts/publish
echo "Built artifacts/$name.zip for Jellyfin $abi"
