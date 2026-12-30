"""Checks Sports Center inside Jellyfin's own navigation, driven with remote keys only.

Needs start_jellyfin.sh and fixture_server.py running, with the File Transformation, Custom Tabs and Plugin Pages
plugins installed in that Jellyfin. Usage: navigation.py <jellyfin url> <fixture url> <screenshot dir>
"""
import json
import pathlib
import sys
import urllib.request

from playwright.sync_api import expect, sync_playwright

JELLYFIN, FIXTURE, SHOTS = sys.argv[1], sys.argv[2], pathlib.Path(sys.argv[3])
SNIPPET = (pathlib.Path(__file__).parents[2] / 'frontend/public/tab.html').read_text()
LG_2020 = 'Mozilla/5.0 (Web0S; Linux/SmartTV) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/68.0.3440.106 Safari/537.36 WebAppManager'
CUSTOM_TABS, SPORTS_CENTER = 'fbacd0b6fd464a05b0a42045d6a135b0', '6d1f3b0e52a74f0c9b7e3c8a41d2e975'
AUTH = 'MediaBrowser Client="test", Device="test", DeviceId="navigation-test", Version="1"'
SHOTS.mkdir(parents=True, exist_ok=True)


def call(path, body=None, token=''):
    headers = {'Content-Type': 'application/json', 'Authorization': AUTH + (f', Token="{token}"' if token else '')}
    data = None if body is None else json.dumps(body).encode()
    with urllib.request.urlopen(urllib.request.Request(JELLYFIN + path, data, headers), timeout=20) as response:
        return json.loads(response.read() or 'null')


def configure():
    token = call('/Users/AuthenticateByName', {'Username': 'tester', 'Pw': 'tester'})['AccessToken']
    call(f'/Plugins/{CUSTOM_TABS}/Configuration', {'Tabs': [{'Title': 'Sports Center', 'ContentHtml': SNIPPET}]}, token)
    settings = call(f'/Plugins/{SPORTS_CENTER}/Configuration', token=token)
    settings['Sources'] = [{'Name': 'Primary', 'BaseUrl': FIXTURE + '/feed.json', 'Adapter': 'json-feed', 'Enabled': True,
                            'AllowedHosts': [], 'AllowPrivateNetwork': True}]
    call(f'/Plugins/{SPORTS_CENTER}/Configuration', settings, token)


def sign_in(page):
    page.goto(JELLYFIN + '/web/')
    page.wait_for_timeout(4000)
    if not page.locator('#txtManualName').is_visible():
        page.locator('.btnManual').click()
    page.locator('#txtManualName').fill('tester')
    page.locator('#txtManualPassword').fill('tester')
    page.locator('.manualLoginForm button[type=submit]').click()
    page.wait_for_url('**/home**')
    page.wait_for_timeout(4000)


def app(page):
    # Jellyfin keeps closed tabs loaded, so there can be two copies. Only the open one takes up space.
    frames = [f for f in page.frames if f.url.split('#')[0].endswith('/SportsCenter/')]
    return next(f for f in frames if f.evaluate('frameElement.getBoundingClientRect().width > 0'))


def has_remote(page):
    page.wait_for_timeout(600)
    return any('/SportsCenter/' in f.url and f != page.main_frame and f.evaluate('document.hasFocus()') for f in page.frames)


def focused(page):
    return page.evaluate('document.activeElement.textContent.trim()')


def press(page, *keys):
    for key in keys:
        page.keyboard.press(key)
        page.wait_for_timeout(250)


def press_back(page):
    # A webOS remote sends key code 461, which Playwright has no name for.
    target = app(page) if has_remote(page) else page
    target.evaluate('''() => (document.activeElement || document.body).dispatchEvent(
        new KeyboardEvent("keydown", { keyCode: 461, which: 461, key: "GoBack", bubbles: true, cancelable: true }))''')
    page.wait_for_timeout(600)


def step(text):
    print('ok  ', text, flush=True)


configure()
with sync_playwright() as p:
    browser = p.chromium.launch(channel='chrome', args=['--autoplay-policy=no-user-gesture-required'])

    page = browser.new_context(viewport={'width': 1920, 'height': 1080}, user_agent=LG_2020).new_page()
    sign_in(page)
    assert not has_remote(page), 'the unopened tab took the remote'
    step('TV: the remote stays with Jellyfin while the tab is closed')

    # Jellyfin starts on a library card, or on a header button when there are no libraries.
    for key in ['ArrowUp'] * 4 + ['ArrowLeft'] * 6 + ['ArrowRight'] * 6:
        if focused(page) == 'Sports Center':
            break
        press(page, key)
    assert focused(page) == 'Sports Center', focused(page)
    press(page, 'Enter')
    page.wait_for_timeout(1500)
    if not has_remote(page):
        press(page, 'ArrowDown')
    assert has_remote(page), 'the open tab did not get the remote'
    page.screenshot(path=SHOTS / 'tv-tab.png')
    assert page.evaluate('''() => { const r = document.querySelector("iframe.sportsCenterFrame").getBoundingClientRect();
        return r.top > 40 && Math.abs(r.bottom - innerHeight) < 2 && scrollY === 0 }'''), 'the tab does not fit the screen'
    step('TV: the tab opens, fits the screen and takes the remote')

    press(page, 'ArrowDown', 'ArrowDown', 'Enter')
    app(page).wait_for_function('() => { const v = document.querySelector("video"); return v && v.currentTime > 1 }', timeout=25000)
    page.screenshot(path=SHOTS / 'tv-tab-player.png')
    press_back(page)
    expect(app(page).get_by_role('heading', name='Live now')).to_be_visible()
    assert has_remote(page)
    step('TV: a game plays, and Back returns to the games')

    press_back(page)
    assert not has_remote(page) and focused(page) == 'Sports Center', focused(page)
    press(page, 'ArrowLeft')
    assert focused(page) != 'Sports Center'
    press(page, 'ArrowRight', 'ArrowDown')
    assert has_remote(page), 'Down did not go back into the tab'
    press(page, *['ArrowUp'] * 6)
    assert not has_remote(page) and focused(page) == 'Sports Center', focused(page)
    step('TV: Back and Up both return to the Jellyfin tabs, and Down goes back in')

    page.goto(JELLYFIN + '/web/#/userpluginsettings.html?pageUrl=/SportsCenter/tab.html')
    page.wait_for_timeout(5000)
    expect(app(page).get_by_role('heading', name='Live now')).to_be_visible()
    assert has_remote(page)
    page.screenshot(path=SHOTS / 'tv-page.png')
    press_back(page)
    page.wait_for_timeout(1500)
    assert 'userpluginsettings' not in page.url, page.url
    step('TV: the Plugin Pages entry opens, takes the remote, and Back leaves it')

    page = browser.new_context(viewport={'width': 1440, 'height': 900}).new_page()
    sign_in(page)
    page.get_by_role('link', name='Sports Center').first.click()
    page.wait_for_timeout(3000)
    expect(app(page).get_by_role('heading', name='Live now')).to_be_visible()
    page.screenshot(path=SHOTS / 'desktop-tab.png')
    step('Desktop: the tab opens')
    page.locator('header button').last.click()
    page.locator('a[href*="userpluginsettings"]').click()
    page.wait_for_timeout(3000)
    expect(app(page).get_by_role('heading', name='Live now')).to_be_visible()
    page.screenshot(path=SHOTS / 'desktop-page.png')
    step('Desktop: the user menu entry opens')
    browser.close()
print('ALL PASSED')
