// Local Edge and a synthetic host. Optionally pass another platform's source folder.
const { chromium } = require('playwright');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const { owner, library, installBridge } = require('./bridge.cjs');

(async () => {
  const browser = await chromium.launch({
    executablePath: path.join(process.env['ProgramFiles(x86)'], 'Microsoft/Edge/Application/msedge.exe'),
    headless: true,
    args: ['--disable-background-networking', '--disable-gpu'],
  });
  try {
    const root = path.resolve(process.argv[2] || path.join(__dirname, '..'));
    const ui = path.join(root, 'ui');
    const origin = 'https://search.test.invalid';
    const page = await browser.newPage({ viewport: { width: 1280, height: 800 }, serviceWorkers: 'block' });
    const errors = [];
    page.on('pageerror', (e) => errors.push(e.message));
    page.setDefaultTimeout(4500);
    await page.route('**/*', (route) => {
      const url = new URL(route.request().url());
      const file = path.join(ui, url.pathname);
      if (url.origin !== origin || !file.startsWith(ui + path.sep) || !fs.existsSync(file)) return route.abort();
      return route.fulfill({ path: file });
    });
    const original = library('ready');
    const rom = (id, platform, name) => ({ ...original.games[0], id, platform, name,
      path: 'Z:/Test/' + name + (platform === 'PlayStation' ? '.cue' : '.iso') });
    original.games = [
      rom('one', 'PlayStation', 'River (Disc 1)'), rom('two', 'PlayStation', 'River (Disc 2)'),
      rom('ps2', 'PlayStation 2', 'Valley'), rom('handheld', 'Nintendo 3DS', 'Harbor'),
      rom('gba', 'Game Boy Advance', 'Meadow'), rom('hidden', 'PlayStation', 'Secret')
    ];
    const player = { id: owner, name: 'One', face: 0, hidden: ['hidden'], meta: { gba: { notes: 'Test note' } } };
    await page.addInitScript(installBridge, {
      init: { roster: [player], full: true, launchFull: true, version: '2.14.16' },
      entry: { players: { current: owner, players: [player] }, running: [], library: original },
      checkpoint: {},
    });
    if (path.basename(root) === 'Linux') await page.addInitScript(() => (window.webkit = {}));
    await page.goto(origin + '/hub.html');
    await page.locator('.player-card[data-a=switch]').first().click();
    await page.waitForSelector('.landing');
    await page.waitForFunction(() => [...document.querySelectorAll('svg.icon use')].some(
      (use) => use.getAttribute('href').startsWith('symbols.svg#') && use.getBBox().width > 0
    ));
    assert.equal(await page.evaluate(() => icon('bad" onclick="x').includes('<use')), false);
    console.log('PASS local SVG symbols render and unknown icon names cannot create markup.');
    const pad = (key) => page.evaluate((k) => window.fakePad(k), key);
    const focus = () => page.evaluate(() => document.activeElement.dataset.a);
    const search = page.locator('header [data-a=search]');
    await search.focus();
    await page.keyboard.press('Enter');
    await page.locator('#search').waitFor();
    assert.equal(await page.evaluate(() => document.activeElement.id), 'search');
    await page.keyboard.press('Escape');
    assert.equal(await focus(), 'search');
    await pad('a');
    await page.locator('#search').waitFor();
    await pad('b');
    assert.equal(await focus(), 'search');
    assert.ok(await page.evaluate(() => {
      const el=document.activeElement, style=getComputedStyle(el), box=el.getBoundingClientRect();
      return box.width>0 && box.bottom<=innerHeight && (style.outlineStyle!=='none'||style.boxShadow!=='none');
    }));
    console.log('PASS Select and Enter open Search. Escape and Back restore visible focus.');
    for (const [term,id] of [['PS1','one'],['psx','one'],['PlayStation 1','one'],['PS2','ps2'],
      ['GBA','gba'],['3ds','handheld'],['Test note','gba'],['secret',null]]) {
      await page.keyboard.press('Control+f');
      await page.locator('#search').fill(term);
      await page.keyboard.press('Enter');
      await page.waitForFunction(t => !modal && query === t, term);
      assert.deepEqual(await page.evaluate(() => results().map(g => g.id)),id?[id]:[],term);
    }
    await page.evaluate(() => go('Library','PlayStation'));
    const opt=page.locator('#filter option:checked');
    assert.equal(await opt.innerText(),'PlayStation (PS1)');
    assert.equal(await opt.getAttribute('value'),'PlayStation');
    assert.equal(await page.evaluate(() => displayTools.discIds(results()[0].id).length),2);
    assert.deepEqual(errors, []);
    console.log('PASS PS1, PSX, PS2, handhelds, notes, hidden games and disc grouping.');
  } finally {
    await browser.close();
  }
})().catch((e) => { console.error(e); process.exitCode = 1; });
