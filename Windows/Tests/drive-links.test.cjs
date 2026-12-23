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
    const origin = 'https://drives.test.invalid';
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
    original.cfg.sources = [{ path: 'A:/Library', deep: true }, { path: 'B:/Library', deep: true }];
    original.cfg.manual = [];
    const game = original.games[0];
    game.id = 'old';
    game.path = 'A:/Library/Orbit.gb';
    original.games.push({ ...game, id: 'copy', path: 'B:/Library/Orbit.gb' });
    const player = {
      id: owner, name: 'One', face: 0, fav: ['old', 'copy'], dock: ['copy'],
      folders: [{ id: 'one', name: 'Arcade', ids: ['copy', 'old'] }], orders: { Grid6: ['copy'] },
      log: [{ id: 'old', owner, seconds: 4, begin: 1 }, { id: 'copy', owner, seconds: 3, begin: 2 }],
      meta: { old: { name: 'Custom', notes: 'Original', shots: ['a'] }, copy: { notes: 'Details', shots: ['b'] } },
    };
    await page.addInitScript(installBridge, {
      init: { roster: [player], full: true, launchFull: true, version: '2.14.16' },
      entry: { players: { current: owner, players: [player] }, running: [], library: original },
      checkpoint: {},
    });
    if (path.basename(root) === 'Linux') await page.addInitScript(() => (window.webkit = {}));
    await page.goto(origin + '/hub.html');
    await page.locator('.player-card[data-a=switch]').first().click();
    await page.waitForSelector('.landing');
    const pad = (key) => page.evaluate((k) => window.fakePad(k), key);
    const focus = () => page.evaluate(() => document.activeElement.dataset.a);
    const first = page.locator('.dialog [data-a=unlink]').first();
    await page.evaluate(() => {
      window.deferOp = 'unlink';
      settings('Library');
    });
    await first.focus();
    await page.keyboard.press('Enter');
    assert.equal(await focus(), 'back');
    await page.keyboard.press('Escape');
    assert.equal(await focus(), 'unlink');
    await pad('a');
    assert.equal(await focus(), 'back');
    await pad('b');
    assert.equal(await focus(), 'unlink');
    assert.equal(await page.evaluate(() => testCalls.some((x) => x.op === 'unlink')), false);
    console.log('PASS Enter and Select open on Cancel. Escape and Back restore focus without unlinking.');
    await page.keyboard.press('Enter');
    await pad('down');
    assert.equal(await focus(), 'unlinkAll');
    assert.ok(await page.evaluate(() => {
      const el = document.activeElement, style = getComputedStyle(el), box = el.getBoundingClientRect();
      return box.top >= 0 && box.bottom <= innerHeight && (style.outlineStyle !== 'none' || style.boxShadow !== 'none');
    }));
    await pad('a');
    await page.waitForFunction(() => !!window.replyLater);
    const fresh = structuredClone(original);
    fresh.cfg.sources.shift();
    fresh.games = [{ ...original.games[1], id: 'old' }];
    fresh.driveOwner = owner;
    fresh.driveAliases = { copy: 'old' };
    await page.evaluate((result) => window.replyLater(result), fresh);
    await page.waitForFunction(() => G.length === 1 && modal === 'settings');
    assert.equal(await focus(), 'addmenu');
    const data = await page.evaluate(() => {
      const saves = () => testCalls.filter((m) => m.op === 'save');
      const count = saves().length;
      setLib(lib);
      return { player: structuredClone(P), path: byID.old.path, repeated: count !== saves().length };
    });
    assert.equal(data.repeated, false);
    assert.equal(data.path, 'B:/Library/Orbit.gb');
    assert.deepEqual(data.player.fav, ['old']);
    assert.deepEqual(data.player.dock, ['old']);
    assert.deepEqual(data.player.folders[0].ids, ['old']);
    assert.deepEqual(data.player.orders.Grid6, ['old']);
    assert.deepEqual(data.player.log.map((x) => [x.id, x.seconds]), [['old', 4], ['old', 3]]);
    assert.deepEqual(data.player.meta.old, { name: 'Custom', notes: 'Original\n\nDetails', shots: ['a', 'b'] });
    assert.ok(await page.evaluate(() => {
      P.fav = ['copy'];
      setLib({ ...lib, driveOwner: 'someone-else' });
      return P.fav[0] === 'copy';
    }));
    assert.deepEqual(errors, []);
    console.log('PASS One remaining path, visible focus, both histories, favorites, collections, metadata and owner checks.');
  } finally {
    await browser.close();
  }
})().catch((e) => { console.error(e); process.exitCode = 1; });
