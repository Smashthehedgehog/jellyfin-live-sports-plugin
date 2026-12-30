"""A stand-in sports site for tests: invented teams and generated test-pattern video. Never shipped with the plugin.

Usage: fixture_server.py <public base url> <work dir>
"""
import http.server
import json
import pathlib
import subprocess
import sys
from datetime import datetime, timedelta, timezone

BASE, WORK = sys.argv[1].rstrip('/'), pathlib.Path(sys.argv[2])
STATE = {'primary': 'up'}


def make_media():
    source = ['-f', 'lavfi', '-i', 'testsrc2=size=640x360:rate=25', '-f', 'lavfi', '-i', 'sine=frequency=330:sample_rate=48000']
    h264 = ['-c:v', 'libx264', '-preset', 'ultrafast', '-pix_fmt', 'yuv420p', '-g', '50', '-c:a', 'aac']
    vp9 = ['-c:v', 'libvpx-vp9', '-deadline', 'realtime', '-cpu-used', '8', '-b:v', '300k', '-g', '50', '-c:a', 'libopus']
    ffmpeg = ['ffmpeg', '-loglevel', 'error', '-y']
    for name in ('hls', 'dash', 'hls9'):
        (WORK / name).mkdir(parents=True, exist_ok=True)
    subprocess.run([*ffmpeg, *source, '-t', '40', *h264, '-movflags', '+faststart', str(WORK / 'game.mp4')], check=True)
    subprocess.run([*ffmpeg, *source, '-t', '40', *vp9, '-f', 'dash', '-seg_duration', '2', 'manifest.mpd'], check=True, cwd=WORK / 'dash')
    # VP9 and FLAC in HLS, because open-source Chromium 68 has no H.264 or AAC, and no Opus in MP4.
    subprocess.run([*ffmpeg, *source, '-t', '40', *vp9[:-1], 'flac', '-f', 'hls', '-hls_time', '2', '-hls_playlist_type', 'vod', '-hls_segment_type', 'fmp4', '-strict', '-2', 'index.m3u8'], check=True, cwd=WORK / 'hls9')
    # A real live playlist: segments appear and expire while the test runs.
    return subprocess.Popen(['ffmpeg', '-loglevel', 'error', '-y', '-re', *source, *h264, '-f', 'hls', '-hls_time', '2', '-hls_list_size', '5',
                             '-hls_flags', 'delete_segments', 'index.m3u8'], cwd=WORK / 'hls')


def at(hours):
    return (datetime.now(timezone.utc).replace(minute=0, second=0, microsecond=0) + timedelta(hours=hours)).isoformat()


def game(sport, league, away, home, hours, status, stream=None, **extra):
    return dict(sport=sport, league=league, awayTeam=away, homeTeam=home, startTime=at(hours), status=status,
                playbackUrl=stream and f'{BASE}/{stream}', eventUrl=f'{BASE}/page', **extra)


def feed():
    return {'events': [
        game('Basketball', 'Test Hoops', 'Harbor Gulls', 'Summit Rams', -1, 'live', 'hls/index.m3u8', score='51-48'),
        game('Hockey', 'Test Ice', 'Coast Seals', 'Pine Owls', -1, 'in progress', 'dash/manifest.mpd', score='2-1'),
        game('Soccer', 'Test Premier', 'River FC', 'Lake FC', -1, 'halftime', 'game.mp4', score='0-0'),
        game('Tennis', 'Test Open', 'Ana Vale', 'Mira Stone', -1, 'live', 'hls9/index.m3u8'),
        game('Baseball', 'Test Diamond', 'Dune Foxes', 'Mill Badgers', -1, 'live', 'embed', streamType='embed'),
        game('Football', 'Test Gridiron', 'Broken Arrows', 'Iron Mules', -1, 'live', 'missing.m3u8'),
        game('Boxing', 'Test Fights', '', '', 26, 'scheduled', title='Saturday Fight Card'),
        *[game(s, l, a, h, n, 'scheduled') for s, l, a, h, n in [
            ('Basketball', 'Test Hoops', 'Canyon Kites', 'Delta Bears', 2),
            ('Football', 'Test Gridiron', 'Granite Bulls', 'Prairie Storm', 5),
            ('Soccer', 'Test Premier', 'Old Town United', 'Westgate Rovers', 20),
            ('Hockey', 'Test Ice', 'North Bay Elks', 'Frost Harbor', 24),
            ('Baseball', 'Test Diamond', 'Orchard Crows', 'Lantern City', 30),
            ('Tennis', 'Test Open', 'Ida Brook', 'June Farrow', 44)]],
    ]}


def schema_page():
    data = {'@context': 'https://schema.org', '@type': 'SportsEvent', 'name': 'Backup Site Game', 'sport': 'Soccer', 'startDate': at(3),
            'homeTeam': {'name': 'Fallback Town'}, 'awayTeam': {'name': 'Reserve City'}}
    return f'<html><script type="application/ld+json">{json.dumps(data)}</script></html>'


class Handler(http.server.SimpleHTTPRequestHandler):
    def __init__(self, *args):
        super().__init__(*args, directory=str(WORK))

    extensions_map = {'': 'application/octet-stream', '.m3u8': 'application/vnd.apple.mpegurl', '.mpd': 'application/dash+xml',
                      '.mp4': 'video/mp4', '.m4s': 'video/iso.segment', '.ts': 'video/mp2t'}

    def reply(self, body, kind='text/html', status=200):
        self.send_response(status)
        self.send_header('Content-Type', kind)
        self.end_headers()
        self.wfile.write(body.encode())

    def do_GET(self):
        path = self.path.split('?')[0]
        if path == '/feed.json':
            up = STATE['primary'] == 'up'
            self.reply(json.dumps(feed()) if up else 'down', 'application/json', 200 if up else 503)
        elif path == '/schedule':
            self.reply(schema_page())
        elif path == '/embed':
            self.reply('<body style="background:#024;color:#fff">Provider player</body>')
        elif path in ('/up', '/down'):
            STATE['primary'] = path[1:]
            self.reply('ok')
        else:
            super().do_GET()

    def end_headers(self):
        self.send_header('Access-Control-Allow-Origin', '*')
        self.send_header('Cache-Control', 'no-store')
        super().end_headers()

    def log_message(self, *args):
        pass


if __name__ == '__main__':
    live = make_media()
    try:
        http.server.ThreadingHTTPServer(('0.0.0.0', int(BASE.rsplit(':', 1)[1])), Handler).serve_forever()
    finally:
        live.kill()
