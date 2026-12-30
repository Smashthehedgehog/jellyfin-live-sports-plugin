// Runs the app in real Chromium 68, the engine in 2020 LG TVs. It has no H.264, so the streams here are VP9.
// Usage: node chromium68.js <chromium 68 binary> <jellyfin url> <screenshot dir>     (needs puppeteer@1.4.0)
const assert = require('assert');
const puppeteer = require('puppeteer');

const [binary, jellyfin, shots] = process.argv.slice(2);
const app = jellyfin + '/SportsCenter/';

(async () => {
  const browser = await puppeteer.launch({ executablePath: binary, args: ['--no-sandbox', '--autoplay-policy=no-user-gesture-required'] });
  console.log(await browser.version());
  const page = await browser.newPage();
  await page.setViewport({ width: 1920, height: 1080 });
  await page.setUserAgent('Mozilla/5.0 (Web0S; Linux/SmartTV) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/68.0.3440.106 Safari/537.36 WebAppManager');
  const problems = [];
  page.on('pageerror', (e) => problems.push(e.message));
  const wait = (ms) => new Promise((done) => setTimeout(done, ms));

  await page.goto(app);
  await page.waitForSelector('.sign-in input:focus');
  await page.keyboard.type('tester');
  await page.keyboard.press('ArrowDown');
  await page.keyboard.type('tester');
  await page.keyboard.press('Enter');
  await page.waitForSelector('.card');
  await wait(1500);
  await page.screenshot({ path: shots + '/lg-home.png' });
  await page.keyboard.press('ArrowDown');
  await page.keyboard.press('ArrowDown');
  await wait(300);
  await page.screenshot({ path: shots + '/lg-row.png' });
  assert(await page.evaluate(() => document.activeElement.matches('.card')), 'the remote reaches a card');

  for (const [team, kind] of [['Mira Stone', 'HLS through hls.js'], ['Pine Owls', 'DASH through dash.js']]) {
    await page.goto(app + '#/live');
    await page.waitForSelector('.card');
    await wait(300);
    await page.evaluate((name) => Array.from(document.querySelectorAll('.card')).find((c) => c.textContent.includes(name)).click(), team);
    try {
      await page.waitForFunction(() => { const v = document.querySelector('video'); return v && v.currentTime > 1.5 && v.videoWidth > 0; }, { timeout: 20000 });
    } catch (e) {
      throw new Error(kind + ' did not play: ' + (await page.evaluate(() => document.querySelector('main').innerText)) + ' ' + problems);
    }
    await page.screenshot({ path: shots + '/lg-player.png' });
    console.log('ok   ' + kind);
  }
  assert.deepStrictEqual(problems, []);
  console.log('ALL PASSED');
  await browser.close();
})().catch((e) => { console.error(e); process.exit(1); });
