# Sports Center for Jellyfin

A live sports dashboard that runs inside your Jellyfin server. It lists games from sources you choose, plays the streams those
sources publish, and can sit in Jellyfin's own navigation bar, including on LG TVs with the ordinary remote.

**It comes with no games and no built-in service.** You add up to three sources: a primary and two fallbacks. Use only sources that
are allowed to show the games. **[Add your own source](docs/adding-a-source.md)** shows how, with a complete example.

Built for **Jellyfin 12.4** (.NET 10), the version in the Umbrel app store.

## Try it on your computer first

Needs only Git and [Docker Desktop](https://www.docker.com/products/docker-desktop/):

```
git clone https://github.com/Smashthehedgehog/jellyfin-live-sports-plugin.git
cd jellyfin-live-sports-plugin
```

Then, in that folder:

```
docker compose -f tests/local/docker-compose.yml up --build
```

The first run takes several minutes; later ones are quick. When it prints "Jellyfin 12.4.0 is ready", open
`http://localhost:8096/SportsCenter/` and sign in as **tester / tester**. You get the Jellyfin version Umbrel uses, this plugin built
from the code in this folder, and demo games with working HLS, DASH and MP4 streams.

- **After changing code:** press Ctrl+C and run the same command again. Your settings are kept.
- **Start over:** `docker compose -f tests/local/docker-compose.yml down -v`
- **Try it on the TV:** set `DEMO_HOST` to your computer's IP address before the first start (PowerShell: `$env:DEMO_HOST="192.168.1.20"`),
  then open `http://192.168.1.20:8096/SportsCenter/` on the TV. Windows may ask to let Docker through the firewall.
- **Port 8096 in use:** set `JELLYFIN_PORT` the same way.

### Check a source

Shows what an adapter reads from a page, using the same code and rules as the plugin. No server or sign-in needed:

```
docker compose -f tests/local/docker-compose.yml run --rm --build check https://example.com/schedule schema-org
```

It prints the games, their status, and for started games the stream or the reason there is none. Add `--allow video.example.com` for a
separate video host, or `--private` for a feed on your own network. It always runs the current code, so it works as the quick loop
while writing an adapter. With the .NET 10 SDK installed, this is faster:
`dotnet run --project backend/SportsCenter.Api -- check https://example.com/schedule schema-org`

Once a source reads correctly here, add it in the test server under Dashboard, Sports Center.

## Install on Umbrel

**The ownership step matters: Jellyfin 12.4 will not start at all if it cannot write to a plugin's folder.**

1. Download the zip from [Releases](https://github.com/Smashthehedgehog/jellyfin-live-sports-plugin/releases) and extract it, or
   [build it yourself](#build-and-test). Copy the folder inside to your Umbrel. On your computer, next to that folder:

   ```
   scp -r SportsCenter_1.1.0.0 umbrel@umbrel.local:
   ```

2. Open a terminal on the Umbrel (Settings, Advanced settings, Terminal, umbrelOS; or SSH) and run:

   ```
   cd ~/umbrel/app-data/jellyfin/data/config/data/plugins
   sudo cp -r ~/SportsCenter_1.1.0.0 .
   sudo chown -R 1000:1000 SportsCenter_1.1.0.0
   ```

   If the `plugins` folder does not exist, start Jellyfin once and look again.

3. Restart Jellyfin: right-click its icon on the Umbrel home screen and choose Restart.
4. In Jellyfin, open Dashboard. **Sports Center** is in the side menu under Plugins. Add your sources and save.
5. Open `http://umbrel.local:8096/SportsCenter/` in any browser to check it. To put it inside Jellyfin, see the next section.

On other systems the steps are the same; only the location of Jellyfin's `plugins` folder and the user it runs as differ.

If something goes wrong, see [Roll back](#roll-back).

## Add it to Jellyfin's navigation

Jellyfin has no official way for a plugin to add a tab, so this relies on companion plugins by another developer
([IAmParadox27](https://github.com/IAmParadox27)). They change Jellyfin's web pages as they are served, so read about them before
installing. The LG TV app shows the server's web pages, so the tab appears there too.

1. Dashboard, Plugins, Repositories: add `https://www.iamparadox.dev/jellyfin/plugins/manifest.json`.
2. Install **File Transformation** and **Custom Tabs**, then restart Jellyfin.
3. Open the Custom Tabs settings and add a tab. Title: `Sports Center`. HTML content: everything in
   [`frontend/public/tab.html`](frontend/public/tab.html).
4. Reload Jellyfin. On the TV, close the Jellyfin app fully and open it again.

**Or a menu entry instead of a tab:** install **Plugin Pages** in place of Custom Tabs and restart. Sports Center adds itself to the user
menu; there is nothing to paste.

Each release of these plugins fits one exact Jellyfin version. Before upgrading Jellyfin, check that they have a matching release.

### With a TV remote

| Button | What it does |
| --- | --- |
| Arrows, OK | Move and select. Opening the tab puts you on its first button. |
| Up, from the top row | Returns to Jellyfin's tabs |
| Back | Goes back one screen, then returns to Jellyfin's tabs |

If you used an earlier version, replace the tab's HTML with the current `tab.html`. The old `autofocus` and `onload` attributes take the
remote away from Jellyfin's home screen before the tab is even open.

Without the companion plugins, `/SportsCenter/` still works in any browser, including the TV's.

## Choose the websites

Either place works. Sources saved in the plugin page win over the ones in code.

- **Plugin page:** Dashboard, Sports Center. Changes apply as soon as you save.
- **In code:** `backend/SportsCenter.Core/SportsSourceSettings.cs`, then rebuild.

| Setting | Meaning |
| --- | --- |
| Website address | The page that lists games. Must be `https`. |
| How to read it | Which adapter to use (next section). |
| Extra allowed hosts | Other hosts this source may use, usually its video host. Streams anywhere else are refused. |
| My own feed on my home network | Allows `http` and private addresses for this source. Leave off for anything on the internet. |
| Minutes between refreshes | 5 by default. |

The primary is tried first on every refresh. A fallback is used only when the sources above it fail or list no games, and the
primary takes over again once it recovers. If every source is down, the last good list stays up for 24 hours after each game's start.

## Source adapters

An adapter is the only code that knows how a particular site is laid out.

- **`schema-org`** reads the [SportsEvent](https://schema.org/SportsEvent) data many sites embed for search engines.
  Streams come only from a `VideoObject` the site published with the game.
- **`json-feed`** reads this format, handy for a feed you produce yourself:

  ```json
  { "events": [ {
    "homeTeam": "Summit Rams", "awayTeam": "Harbor Gulls",
    "title": "Only needed when there are no teams",
    "sport": "Basketball", "league": "Example League",
    "startTime": "2026-01-10T19:00:00-06:00",
    "status": "live", "score": "51-48",
    "homeLogo": "https://…", "awayLogo": "https://…",
    "eventUrl": "https://…", "playbackUrl": "https://…/index.m3u8", "streamType": "hls"
  } ] }
  ```

  `score` is away-home, matching the order on the card. `status`: upcoming, live, halftime, paused or finished. `streamType`: hls, dash, video or embed; optional when the URL ends in
  `.m3u8`, `.mpd`, `.mp4` or `.webm`.

**For a site that has neither,** write a small adapter: [Add your own source](docs/adding-a-source.md) walks through a complete example.
Use only sites that are allowed to show the games. Sports Center does not get around logins, DRM, ads or bot checks.

A game is marked live only when its source says so. One whose start time has passed without confirmation is listed as "Not confirmed live".

## Build and test

Needs the .NET 10 SDK, Node.js 22.22.2 or newer, and Python 3.

```
./scripts/build-plugin.sh                 # artifacts/SportsCenter_1.1.0.0, and the same as a zip
dotnet test tests/backend
cd frontend && npm test
```

Without those installed, Docker can build the plugin into `artifacts`:

```
docker build -f tests/local/Dockerfile --target package --output artifacts .
```

Browser tests need Docker, FFmpeg, Chrome and Python Playwright:

```
python3 tests/integration/fixture_server.py http://172.17.0.1:9977 /tmp/fixture &
./tests/integration/start_jellyfin.sh /tmp/jellyfin-test       # run as root
python3 tests/integration/e2e.py http://localhost:8096 http://172.17.0.1:9977 /tmp/shots
```

With the three companion plugins added to that test server, `navigation.py` (same arguments) checks the tab, the menu entry and the remote.

**Jellyfin upgrades:** set `JellyfinVersion` in `Directory.Build.props` to the new server version, rebuild and retest before you
upgrade the server.

## Roll back

The plugin is one folder. With that folder gone, Jellyfin runs as it did before; your library, users and other plugins are not touched.

**Just switch it off** (if Jellyfin still opens): Dashboard, Plugins, Sports Center, turn it off, then restart Jellyfin. Turn it on again the
same way.

**Take it out** (also works when Jellyfin will not start). In a terminal on the Umbrel:

1. Move the plugin out of Jellyfin. Nothing is deleted:

   ```
   mkdir -p ~/sports-center-backup
   sudo mv ~/umbrel/app-data/jellyfin/data/config/data/plugins/SportsCenter_* ~/sports-center-backup/
   ```

2. Restart Jellyfin: right-click its icon on the Umbrel home screen and choose Restart.
3. Check that Jellyfin opens. `http://umbrel.local:8096/SportsCenter/` should no longer be found.

**Go back to an earlier version:** do step 1, put the version you want back, then restart:

```
cd ~/umbrel/app-data/jellyfin/data/config/data/plugins
sudo cp -r ~/sports-center-backup/SportsCenter_1.1.0.0 .
sudo chown -R 1000:1000 SportsCenter_1.1.0.0
```

Your source settings are kept in all three cases. To erase those too, after taking the plugin out:

```
cd ~/umbrel/app-data/jellyfin/data/config/data
sudo rm plugins/configurations/SportsCenter.Jellyfin.xml
sudo rm -r data/sportscenter
```

## Update and back up

- **Update:** raise `Version` in `Directory.Build.props` and build. On the Umbrel, move the old folder out as in
  [Roll back](#roll-back), step 1, so you can return to it. Then install the new folder as above and restart.
- **Back up:** settings are in `…/data/config/data/plugins/configurations/SportsCenter.Jellyfin.xml`. The game list
  (`…/data/config/data/data/sportscenter/events.db`) rebuilds itself.
- **Logs:** Dashboard, Logs, and look for `SportsCenter`. Or on the Umbrel: `sudo docker logs jellyfin_server_1 2>&1 | grep SportsCenter`.

## Troubleshooting

| What you see | What to do |
| --- | --- |
| Jellyfin does not start after installing | Run the `chown` line in step 2, then restart. Or [roll back](#roll-back), which works while Jellyfin is down. |
| The remote does nothing on Jellyfin's home screen | The tab has old HTML. Paste the current `tab.html` into Custom Tabs. |
| The tab is missing | Check that File Transformation and Custom Tabs both match your Jellyfin version, then fully restart the app. |
| "No games listed" | Open Settings in Sports Center to see what each source answered. |
| "No games listed." beside a source | The page loaded but has no data the chosen adapter can read. |
| "which is not allowed for this source" | Add the host it names under Extra allowed hosts. |
| "resolves to a private or reserved address" (in the log) | The address is inside your network. If that is your own feed, tick "my own feed". |
| "The stream could not be loaded" on a computer but it works on the TV | The provider does not allow other websites to play it (CORS). Desktop browsers enforce that; the TV's own player does not. |
| An embedded player stays blank | The provider does not allow embedding. Use "Open on the source site". |
| The arrows do nothing after opening an embedded player | The provider's player has the remote. Press Back. |

## Standalone version (optional)

The same app without the plugin, as two containers. Accounts still come from Jellyfin. Edit `config/sports-sources.json`, then from
this folder on the server:

```
sudo docker compose -f deployment/docker-compose.yml up -d --build
```

Open `http://umbrel.local:8085`. Edits to the file apply at the next refresh.
Restart with `… restart`, read logs with `… logs -f`, stop with `… down`.

| Variable | Default | Meaning |
| --- | --- | --- |
| `JELLYFIN_URL` | `http://jellyfin_server_1:8096` | Where the containers reach Jellyfin |
| `SPORTS_PORT` | `8085` | Port to open in the browser |
| `UMBREL_NETWORK` | `umbrel_main_network` | Docker network Jellyfin is on |

The backend container also reads `DATA_DIR` and `SOURCES_FILE`, which its Dockerfile sets.

## API

All under `/api/sports`, all needing a Jellyfin sign-in except `health`:
`events`, `events/live`, `events/upcoming`, `events/{id}`, `events/{id}/playback`, `search?q=`, `categories`, `sources`, `health`,
and `POST refresh` (at most once every 30 seconds).

## How it is put together

| Folder | Job |
| --- | --- |
| `backend/SportsCenter.Core` | Event model, refresh and failover, SQLite cache, safe fetching, REST API |
| `backend/SportsCenter.Sources` | Website adapters |
| `backend/SportsCenter.Jellyfin` | The plugin: settings page, hosting, serving the frontend |
| `backend/SportsCenter.Api` | Standalone host for the same API |
| `frontend` | React app and player |

## What has been tested

| Verified | How |
| --- | --- |
| Install, settings, sign-in, restart, failover | Real Jellyfin 12.4 in the image Umbrel uses |
| Live HLS, DASH, MP4, embeds, error handling | Desktop Chrome, generated test video |
| Phone layout, touch, live HLS | Chrome emulating a Pixel 7 |
| Tab and menu entry inside Jellyfin, remote only | Jellyfin 12.4 with File Transformation 3.0.3.0, Custom Tabs 0.3.3.0 and Plugin Pages 3.0.3.0 |
| 2020 LG TV layout, tab, remote, HLS and DASH | Chromium 68, the engine in webOS 5, not the TV itself |
| Standalone containers | Docker, against the same Jellyfin |

**Not verified:** a physical LG TV (its built-in HLS player and hardware decoding especially), an actual Umbrel, iPhone and Safari, Firefox,
Android TV, Fire TV, and any real sports website.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md).

## License

GPL-3.0, as Jellyfin's plugin libraries require.
