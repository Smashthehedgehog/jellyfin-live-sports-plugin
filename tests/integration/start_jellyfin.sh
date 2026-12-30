#!/usr/bin/env bash
# Starts a throwaway copy of the Jellyfin image Umbrel uses, with the built plugin installed and a user tester / tester.
# Usage: start_jellyfin.sh <config dir>   (serves on http://localhost:8096)
set -euo pipefail
cd "$(dirname "$0")/../.."
config=$1
image=linuxserver/jellyfin:version-12.4ubu2604
mkdir -p "$config/data/plugins"
cp -r artifacts/SportsCenter_*/ "$config/data/plugins/"
# Jellyfin refuses to start at all if it cannot write to a plugin's folder.
chown -R 1000:1000 "$config"
docker rm -f sports-test >/dev/null 2>&1 || true
docker run -d --name sports-test -p 8096:8096 -e PUID=1000 -e PGID=1000 -v "$config:/config" "$image" >/dev/null
for _ in $(seq 60); do curl -sf http://localhost:8096/System/Info/Public | grep -q '"Version"' && break; sleep 2; done
curl -sf -o /dev/null http://localhost:8096/System/Info/Public || { docker logs sports-test 2>&1 | grep -A5 FTL; exit 1; }
python3 tests/local/setup.py http://localhost:8096
