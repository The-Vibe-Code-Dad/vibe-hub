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
    const current = () => page.evaluate(() => document.activeElement.dataset.a);
    const back = () => page.keyboard.press('Escape');
    const active = () => page.evaluate(() => modal);
    for (const parent of ['quick', 'settings']) {
      await page.evaluate((panel) => (panel === 'quick' ? quick() : settings('System')), parent);
      await page.locator('.dialog [data-a=extra-notes]').click();
      assert.equal(await active(), 'notes');
      assert.equal(await current(), 'back');
      if (process.env.VIBE_CAPTURE && parent === 'quick') {
        await page
          .locator('.dialog')
          .screenshot({ path: path.join(process.env.VIBE_CAPTURE, path.basename(root) + '-notes.png') });
      }
      await back();
      assert.equal(await active(), parent);
      assert.equal(await current(), 'extra-notes');
      await back();
    }
    await page.evaluate(() => go('Media'));
    const service = page.locator('main [data-a=media-open]').nth(1);
    const id = await service.getAttribute('data-v');
    await service.focus();
    await page.evaluate(() => quick());
    await page.evaluate(() => {
      render();
      document.querySelector('header button').focus();
    });
    assert.equal(await page.evaluate(() => dialog.contains(document.activeElement)), true);
    await back();
    assert.equal(await service.evaluate((el) => el === document.activeElement), true);
    await page.evaluate(() =>
      show(
        'test',
        'Fields',
        '<input id="one"><button hidden>Hidden</button><button disabled>Disabled</button><textarea id="two"></textarea>'
      )
    );
    await page.keyboard.press('Tab');
    assert.equal(await page.evaluate(() => document.activeElement.id), 'two');
    await page.keyboard.press('Shift+Tab');
    assert.equal(await page.evaluate(() => document.activeElement.id), 'one');
    await back();

    for (const [action, value] of [
      ['stop', 'fake'],
      ['removeFolder', 'fake'],
      ['unlink', 'folder'],
      ['media-remove', id],
      ['connect-forget', 'grid'],
    ]) {
      await page.evaluate(([a, v]) => act(a, v), [action, value]);
      assert.equal(await current(), 'back', action);
      await page.keyboard.press('Enter');
      assert.equal(await page.evaluate((id) => P.services.some((row) => row.id === id), id), true);
      await page.evaluate(() => close());
    }
    assert.equal(
      await page.evaluate(() =>
        testCalls.some((m) => m.op === 'stop' || m.op === 'unlink' || m.cmd === 'forget')
      ),
      false
    );
    await page.evaluate(() => {
      settings('Integrations');
      return act('connect-account', 'retro');
    });
    await back();
    assert.equal(await page.evaluate(() => document.activeElement.dataset.v), 'retro');
    await back();
    console.log(
      'PASS',
      path.basename(root),
      'dialog boundaries, return after redraw, Tab order, five confirmations and provider focus'
    );

    await page.evaluate(() => (window.failOp = 'save'));
    for (const action of ['pin', 'star', 'delete']) {
      const result = await page.evaluate(
        async ([a, id]) => {
          const before = JSON.stringify(P);
          try {
            await media.handle(a, id);
            return false;
          } catch (e) {
            return e.message === 'Simulated failure' && before === JSON.stringify(P);
          }
        },
        [action, id]
      );
      assert.equal(result, true, action);
    }
    await page.evaluate(() => {
      window.failOp = '';
      P.mediaBrowser = 'Brave';
    });
    await page.evaluate((id) => media.handle('once', id), id);
    assert.equal(await active(), 'mediaPick');
    assert.equal(await page.locator('#rememberBrowser').count(), 0);
    await page.locator('[data-a=media-use][data-v="Built-in"]').click();
    assert.equal(await page.evaluate(() => P.mediaBrowser), 'Brave');
    await page.evaluate((id) => {
      window.deferOp = 'mediaBrowsers';
      const pending = media.handle('once', id);
      settings('System');
      replyLater({ installed: [] });
      return pending;
    }, id);
    assert.equal(await active(), 'settings');
    await page.evaluate((id) => {
      close();
      const pending = media.handle('once', id);
      P = { ...P, id: 'another-player' };
      media.init();
      replyLater({ installed: [] });
      return pending;
    }, id);
    assert.equal(await active(), '');
    console.log(
      'PASS',
      path.basename(root),
      'failed edits, one-time browser and late results after navigation or switch'
    );

    if (!linux) {
      await page.goto(origin + '/pad.html');
      await page.locator('#guideCombo').waitFor({ state: 'attached' });
      for (const [family, expected] of [
        ['ps', 'Create + R1'],
        ['switch', '− + R'],
        ['xbox', 'View + RB'],
      ]) {
        await page.evaluate(
          (family) => receive({ status: true, family, connected: true, buttons: 0 }),
          family
        );
        assert.equal(await page.locator('#guideCombo').inputValue(), 'rb');
        assert.equal(await page.locator('#guideCombo option:checked').textContent(), expected);
      }
      console.log('PASS fallback shortcut labels across three controller families');
    }
    assert.deepEqual(errors, []);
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
