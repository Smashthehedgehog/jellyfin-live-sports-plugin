#!/usr/bin/with-contenv bash
# Runs before Jellyfin starts: installs the freshly built plugin and, the first time, points it at the demo games.
set -e
plugins=/config/data/plugins
mkdir -p "$plugins/configurations"
rm -rf "$plugins"/SportsCenter_*
cp -r /sports-center/SportsCenter_*/ "$plugins/"
settings="$plugins/configurations/SportsCenter.Jellyfin.xml"
if [[ ! -f $settings ]]; then
  cat > "$settings" <<XML
<?xml version="1.0" encoding="utf-8"?>
<PluginConfiguration>
  <Sources>
    <SourceConfig>
      <Name>Primary</Name>
      <BaseUrl>http://demo:9977/feed.json</BaseUrl>
      <Adapter>json-feed</Adapter>
      <Enabled>true</Enabled>
      <AllowedHosts><string>${DEMO_HOST}</string></AllowedHosts>
      <AllowPrivateNetwork>true</AllowPrivateNetwork>
    </SourceConfig>
  </Sources>
</PluginConfiguration>
XML
fi
chown -R abc:abc /config/data
