// Headless Edge exercises local sources only. All native messages use fabricated data.
'use strict';
const path = require('node:path');
const fs = require('node:fs');
const assert = require('node:assert/strict');
const { chromium } = require('playwright');
const { owner, library, installBridge } = require('./bridge.cjs');

async function check(browser, root, linux) {
  const ui = path.resolve(root, 'ui');
  const origin = 'https://flow.test.invalid';
  const errors = [];
  const context = await browser.newContext({
    viewport: { width: 1100, height: 640 },
    serviceWorkers: 'block',
  });
  try {
    await context.route('**/*', (route) => {
      const url = new URL(route.request().url()),
        file = path.resolve(ui, '.' + url.pathname);
      if (url.origin !== origin || !file.startsWith(ui + path.sep) || !fs.existsSync(file))
        return route.abort();
      return route.fulfill({ path: file });
    });
    const page = await context.newPage();
    page.setDefaultTimeout(4000);
    page.on('pageerror', (e) => errors.push(e.message));
    const player = { id: owner, name: 'Nova', face: 0, dock: [], mediaBrowser: 'Built-in' };
    const lib = library('ready');
    lib.cfg.manual = [];
    const entry = { players: { current: owner, players: [player] }, running: [], library: lib };
    if (linux) await page.addInitScript(() => (window.webkit = {}));
    await page.addInitScript(installBridge, {
      init: { roster: [player], full: true, version: fs.readFileSync(path.join(root, 'VERSION'), 'utf8').trim(), guideKey: true, settings: {} },
      entry,
      checkpoint: {},
    });
    await page.goto(origin + '/hub.html');
    await page.locator('.player-card').first().click();
    await page.waitForSelector('.landing');
    await page.evaluate(() => {
      window.deferOp = 'checkUpdate';
      window.originButton = document.querySelector('header button:not([disabled])');
      originButton.focus();
      sendFixture({ openUpdates: true });
    });
    const state = () => page.evaluate(() => modal);
    assert.equal(await state(), 'updates');
    const offer = { available: true, latest: '3.0.0', size: 2097152, platform: 'Test' };
    await page.evaluate((reply) => replyLater(reply), offer);
    await page.waitForSelector('[data-a=installUpdate]');
    assert.equal(await page.evaluate(() => document.activeElement.textContent.trim()), 'Later');
    await page.evaluate(() => fakePad('a'));
    assert.equal(await state(), '');
    assert.ok(await page.evaluate(() => originButton === document.activeElement));
    await page.evaluate(() => fakePad('menu'));
    assert.equal(await state(), 'quick');
    const update = page.locator('.dialog [data-a=checkUpdate]').first();
    assert.equal(await update.textContent().then((x) => x.trim()), 'Update');
    await update.focus();
    await page.evaluate(() => fakePad('a'));
    assert.equal(await state(), 'updates');
    await page.evaluate(() => fakePad('b'));
    assert.equal(await state(), 'quick');
    assert.equal(await page.evaluate(() => document.activeElement.dataset.a), 'checkUpdate');
    await page.evaluate((reply) => replyLater(reply), offer);
    assert.equal(await state(), 'quick');
    await page.keyboard.press('Escape');
    await page.evaluate(() => {
      window.deferOp = '';
      window.failOp = 'checkUpdate';
      sendFixture({openUpdates:true});
    });
    await page.getByText('Update unavailable').waitFor();
    await page.keyboard.press('Escape');
    assert.equal(await state(), '');
    await page.evaluate(() => settings('System'));
    await page.locator('.dialog [data-a=checkUpdate]').first().click();
    await page.getByText('Update unavailable').waitFor();
    await page.keyboard.press('Escape');
    assert.equal(await state(), 'settings');
    assert.equal(await page.evaluate(() => document.activeElement.dataset.a), 'checkUpdate');
    await page.keyboard.press('Escape');
    await page.evaluate(() => {
      show('keep', 'Still working', '<button>Keep</button>');
      sendFixture({openUpdates:true});
    });
    assert.equal(await state(), 'keep');
    assert.equal(await page.evaluate(() => testCalls.some((m) => m.op === 'installUpdate')), false);
    await page.goto(origin + '/pad.html');
    for (const width of [670, 830, 1030]) {
      await page.setViewportSize({width, height: 650});
      const box = await page.locator('header #update').boundingBox();
      assert.ok(box && box.x >= 0 && box.x + box.width <= width && box.height >= 30, 'Pad header at '+width);
      assert.ok(await page.evaluate(() => {
        const hub = document.getElementById('hub').getBoundingClientRect();
        return hub.right <= innerWidth && hub.left > document.getElementById('update').getBoundingClientRect().right;
      }));
    }
    await page.locator('#prefs').focus();
    await page.keyboard.press('Tab');
    assert.equal(await page.evaluate(() => document.activeElement.id), 'update');
    assert.ok(await page.evaluate(() => getComputedStyle(document.activeElement).outlineStyle !== 'none'));
    await page.keyboard.press('Enter');
    assert.equal(await page.evaluate(() => testCalls.filter((m) => m.op === 'openUpdates').length), 1);
    if (linux) {
      await page.evaluate(() => sendFixture({updateAvailable:'3.0.0'}));
      const note = page.getByText('Update available', {exact:true});
      await note.waitFor();
      assert.equal(await page.evaluate(() => document.activeElement.id), 'update');
      assert.equal(await note.evaluate((n) => getComputedStyle(n).pointerEvents), 'none');
      await note.waitFor({state:'detached', timeout:5500});
    }
    assert.deepEqual(errors, []);
    console.log('PASS', linux ? 'Linux' : 'Windows', 'Hub and Pad updates, Later, Back, focus, cancellation, offline, busy and narrow header');
  } finally {
    await context.close();
  }
}

(async () => {
  const executablePath =
    process.env.EDGE_EXE ||
    path.join(process.env['ProgramFiles(x86)'], 'Microsoft/Edge/Application/msedge.exe');
  const browser = await chromium.launch({
    executablePath,
    headless: true,
    args: ['--disable-background-networking', '--disable-gpu'],
  });
  try {
    const root = path.resolve(__dirname, '..');
    await check(browser, root, false);
    if (fs.existsSync(path.resolve(root, '../Linux/ui/hub.html')))
      await check(browser, path.resolve(root, '../Linux'), true);
  } finally {
    await browser.close();
  }
})().catch((e) => {
  console.error(e);
  process.exitCode = 1;
});
