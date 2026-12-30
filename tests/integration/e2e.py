"""End-to-end test against the servers from start_jellyfin.sh and fixture_server.py.

Usage: e2e.py <jellyfin url> <fixture url> <screenshot dir>
"""
import pathlib
import subprocess
import sys
import time
import urllib.request

from playwright.sync_api import TimeoutError as PlaywrightTimeout
from playwright.sync_api import expect, sync_playwright

JELLYFIN, FIXTURE, SHOTS = sys.argv[1], sys.argv[2], pathlib.Path(sys.argv[3])
APP = JELLYFIN + '/SportsCenter/'
LG_2020 = 'Mozilla/5.0 (Web0S; Linux/SmartTV) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/68.0.3440.106 Safari/537.36 WebAppManager'
SHOTS.mkdir(parents=True, exist_ok=True)


def step(text):
    print('ok  ', text, flush=True)


def sign_in(page):
    page.goto(APP)
    page.get_by_label('Username').fill('tester')
    page.get_by_label('Password').fill('tester')
    page.get_by_role('button', name='Sign in').click()


def set_private(page, index):
    # Jellyfin draws its own box over the real checkbox, so the label takes the click.
    if not page.locator(f'#scPrivate{index}').is_checked():
        page.locator(f'label:has(#scPrivate{index})').click()


def open_game(page, home):
    page.goto(APP + '#/live')
    page.locator('.card', has_text=home).click()


def assert_plays(page, name):
    try:
        page.wait_for_function('() => { const v = document.querySelector("video"); return v && v.currentTime > 1.5 && v.videoWidth > 0 }', timeout=20000)
    except PlaywrightTimeout:
        state = page.evaluate('''() => { const v = document.querySelector("video"); return [location.hash, document.querySelector("main").innerText.slice(0, 300),
            v && [v.currentTime, v.readyState, v.networkState, v.paused, v.src, v.error && v.error.message]] }''')
        raise AssertionError(f'{name} did not play: {state}') from None
    first = page.evaluate('document.querySelector("video").currentTime')
    time.sleep(1.5)
    assert page.evaluate('document.querySelector("video").currentTime') > first
    step(f'{name} plays')


with sync_playwright() as p:
    browser = p.chromium.launch(channel='chrome', args=['--autoplay-policy=no-user-gesture-required'])

    # Administrator sets the sources on Jellyfin's own settings page.
    admin = browser.new_context(viewport={'width': 1300, 'height': 1100})
    page = admin.new_page()
    page.goto(JELLYFIN + '/web/')
    page.locator('#txtManualName').fill('tester')
    page.locator('#txtManualPassword').fill('tester')
    page.locator('.manualLoginForm button[type=submit]').click()
    page.wait_for_url('**/home**')
    page.goto(JELLYFIN + '/web/#/configurationpage?name=Sports%20Center')
    expect(page.locator('#scInterval')).not_to_have_value('')
    page.locator('#scUrl0').fill(FIXTURE + '/feed.json')
    page.locator('#scAdapter0').select_option('json-feed')
    set_private(page, 0)
    page.locator('#scUrl1').fill(FIXTURE + '/schedule')
    set_private(page, 1)
    page.screenshot(path=SHOTS / 'admin.png')
    page.locator('#scForm button[type=submit]').click()
    time.sleep(3)
    page.reload()
    expect(page.locator('#scUrl0')).to_have_value(FIXTURE + '/feed.json')
    step('sources saved on the Jellyfin settings page')

    # Same browser: Jellyfin's session is reused, no second sign-in.
    page.goto(APP)
    expect(page.get_by_role('heading', name='Live now')).to_be_visible(timeout=40000)
    step('Jellyfin web session opens Sports Center without signing in again')

    desktop = browser.new_context(viewport={'width': 1440, 'height': 900})
    page = desktop.new_page()
    problems = []
    page.on('pageerror', lambda e: problems.append(str(e)))
    page.on('console', lambda m: 'Content Security' in m.text and problems.append(m.text))
    sign_in(page)
    expect(page.get_by_role('heading', name='Live now')).to_be_visible()
    page.wait_for_timeout(500)
    page.screenshot(path=SHOTS / 'desktop-home.png')
    step('sign-in with a Jellyfin account')

    open_game(page, 'Summit Rams')
    assert_plays(page, 'live HLS')
    page.mouse.move(400, 300)
    page.wait_for_timeout(300)
    page.screenshot(path=SHOTS / 'desktop-player.png')
    page.get_by_role('button', name='Pause').click()
    assert page.evaluate('document.querySelector("video").paused')
    page.get_by_role('button', name='Mute').click()
    assert page.evaluate('document.querySelector("video").muted')
    page.get_by_role('button', name='Fullscreen').click()
    page.wait_for_function('() => document.fullscreenElement')
    page.evaluate('document.exitFullscreen()')
    page.locator('.controls').get_by_role('button', name='Games').click()
    expect(page.get_by_role('heading', name='Live now')).to_be_visible()
    step('pause, mute, fullscreen and return to games')

    open_game(page, 'Pine Owls')
    assert_plays(page, 'DASH')
    open_game(page, 'Lake FC')
    assert_plays(page, 'MP4')
    open_game(page, 'Mill Badgers')
    expect(page.frame_locator('iframe').get_by_text('Provider player')).to_be_visible()
    step('embedded provider player loads')
    open_game(page, 'Iron Mules')
    expect(page.get_by_role('alert')).to_contain_text('could not be loaded', timeout=30000)
    page.screenshot(path=SHOTS / 'desktop-error.png')
    step('a broken stream shows an error with a retry')
    page.goto(APP + '#/search')
    page.get_by_label('Search games').fill('soccer')
    expect(page.locator('.card')).to_have_count(2)
    page.screenshot(path=SHOTS / 'desktop-search.png')
    step('search')
    page.goto(APP + '#/settings')
    expect(page.get_by_text('In use')).to_be_visible()
    page.screenshot(path=SHOTS / 'desktop-settings.png')
    assert not problems, problems
    step('no page errors or blocked content')

    # TV: arrow keys and Back only.
    tv = browser.new_context(viewport={'width': 1920, 'height': 1080}, user_agent=LG_2020)
    page = tv.new_page()
    page.goto(APP)
    expect(page.get_by_label('Username')).to_be_focused()
    page.keyboard.type('tester')
    page.keyboard.press('ArrowDown')
    page.keyboard.type('tester')
    page.keyboard.press('Enter')
    expect(page.get_by_role('heading', name='Live now')).to_be_visible()
    page.wait_for_timeout(500)
    page.screenshot(path=SHOTS / 'tv-home.png')
    page.keyboard.press('ArrowDown')
    page.keyboard.press('ArrowDown')
    page.keyboard.press('ArrowRight')
    page.wait_for_timeout(400)
    page.screenshot(path=SHOTS / 'tv-row.png')
    chosen = page.evaluate('document.activeElement.getAttribute("href")')
    assert chosen and chosen.startswith('#/game/'), chosen
    page.keyboard.press('Enter')
    page.wait_for_selector('.player')
    page.wait_for_timeout(2500)
    page.screenshot(path=SHOTS / 'tv-player.png')
    page.evaluate('window.dispatchEvent(new KeyboardEvent("keydown", {keyCode: 461, key: "GoBack", cancelable: true}))')
    expect(page.get_by_role('heading', name='Live now')).to_be_visible()
    page.wait_for_timeout(300)
    assert page.evaluate('document.activeElement.getAttribute("href")') == chosen
    page.keyboard.press('ArrowLeft')
    page.keyboard.press('ArrowLeft')
    assert page.evaluate('Boolean(document.activeElement.closest("nav"))')
    step('TV: sign-in, choose, watch, Back to the same card, and reach the menu using only the remote')

    phone = browser.new_context(**{k: v for k, v in p.devices['Pixel 7'].items() if k != 'default_browser_type'})
    page = phone.new_page()
    sign_in(page)
    expect(page.get_by_role('heading', name='Live now')).to_be_visible()
    page.wait_for_timeout(500)
    for route, name in (('', 'home'), ('#/live', 'live')):
        page.goto(APP + route)
        page.wait_for_timeout(500)
        assert page.evaluate('document.documentElement.scrollWidth <= innerWidth'), f'{name} scrolls sideways'
        page.screenshot(path=SHOTS / f'phone-{name}.png')
    page.locator('.card', has_text='Summit Rams').tap()
    assert_plays(page, 'phone: live HLS')
    page.screenshot(path=SHOTS / 'phone-player.png')

    # Primary goes down, fallback takes over, primary returns.
    page = desktop.new_page()
    page.goto(APP + '#/settings')

    def refresh():
        time.sleep(31)
        page.get_by_role('button', name='Refresh games').click()
        expect(page.get_by_text('Games refreshed.')).to_be_visible(timeout=20000)

    urllib.request.urlopen(FIXTURE + '/down').read()
    refresh()
    page.goto(APP + '#/')
    expect(page.locator('.card', has_text='Fallback Town')).to_be_visible()
    expect(page.locator('.card', has_text='Summit Rams')).to_have_count(0)
    page.goto(APP + '#/settings')
    expect(page.get_by_text('The site answered HTTP 503.')).to_be_visible()
    page.screenshot(path=SHOTS / 'desktop-failover.png')
    urllib.request.urlopen(FIXTURE + '/up').read()
    refresh()
    page.goto(APP + '#/live')
    expect(page.locator('.card', has_text='Summit Rams')).to_be_visible()
    step('primary fails over to the fallback and takes back over when it recovers')

    subprocess.run(['docker', 'restart', '-t', '20', 'sports-test'], check=True, stdout=subprocess.DEVNULL)
    for _ in range(60):
        try:
            urllib.request.urlopen(JELLYFIN + '/api/sports/health', timeout=3).read()
            break
        except OSError:
            time.sleep(2)
    page.goto(APP + '#/live')
    page.reload()
    expect(page.locator('.card', has_text='Summit Rams')).to_be_visible(timeout=40000)
    step('settings, games and sign-in survive a server restart')
    browser.close()
print('ALL PASSED')
