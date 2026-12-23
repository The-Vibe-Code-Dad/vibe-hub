// Local UI only. Use synthetic catalogue entries and a plain image of known proportions.
'use strict';
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const { chromium } = require('playwright');
const { library, owner, installBridge } = require('./bridge.cjs');

const titles = [
  ['GameCube', 'Ember Vale'],
  ['Game Boy', 'Moon Garden'],
  ['Nintendo 64', 'Summit Run'],
  ['Switch', 'Tidal Isle'],
  ['PlayStation', 'Nova Signal'],
  ['Xbox Series X|S', 'Overdrive'],
  ['SNES', 'Night Circuit'],
  ['PlayStation 2', 'Blue Meridian'],
  ['Game Boy Advance', 'Pocket Sky'],
  ['Wii', 'Daybreak'],
  ['Nintendo DS', 'Dream Harbor'],
  ['PlayStation 4', 'Last Horizon'],
];

async function check(browser, root) {
  const ui = path.join(root, 'ui');
  const origin = 'https://shelf.test.invalid';
  const page = await browser.newPage({
    viewport: { width: 1440, height: 970 },
    serviceWorkers: 'block',
    reducedMotion: 'reduce',
  });
  const errors = [];
  page.on('pageerror', (e) => errors.push(e.message));
  page.setDefaultTimeout(4500);
  try {
    await page.route('**/*', (route) => {
      const url = new URL(route.request().url());
      if (url.href === 'https://assets.vibe.local/media/test.png')
        return route.fulfill({
          contentType: 'image/svg+xml',
          body: '<svg xmlns="http://www.w3.org/2000/svg" width="300" height="400"><rect width="300" height="400" fill="coral" stroke="gold" stroke-width="14"/></svg>',
        });
      if (url.href === 'https://assets.vibe.local/media/wide.png')
        return route.fulfill({
          contentType: 'image/svg+xml',
          body: '<svg xmlns="http://www.w3.org/2000/svg" width="600" height="300"><rect width="600" height="300" fill="teal"/></svg>',
        });
      const file = path.resolve(ui, '.' + url.pathname);
      if (url.origin !== origin || !file.startsWith(ui + path.sep) || !fs.existsSync(file))
        return route.abort();
      return route.fulfill({ path: file });
    });
    const lib = library('ready');
    lib.games = titles.map(([platform, name], n) => ({
      ...lib.games[0],
      id: 'g' + n,
      platform,
      name,
      path: name + (platform === 'Switch' ? '.xci' : '.test'),
    }));
    lib.games.push({
      ...lib.games[4],
      id: 'disc2',
      path: 'Nova Signal (Disc 2).chd',
      name: 'Nova Signal (Disc 2)',
    });
    lib.games[4].path = 'Nova Signal (Disc 1).chd';
    lib.systems = titles.map(([platform]) => platform);
    const player = {
      id: owner,
      name: 'Nova',
      autoCovers: false,
      color: '#76ead3',
      dock: ['g0'],
      fav: ['g0'],
    };
    if (path.basename(root) === 'Linux') await page.addInitScript(() => (window.webkit = {}));
    await page.addInitScript(installBridge, {
      init: {
        roster: [player],
        full: true,
        version: fs.readFileSync(path.join(root, 'VERSION'), 'utf8').trim(),
        guideKey: true,
        settings: {},
      },
      entry: { players: { current: owner, players: [player] }, running: [], library: lib },
      checkpoint: {},
    });
    await page.goto(origin + '/hub.html');
    await page.locator('.player-card').first().click();
    await page.waitForSelector('.landing');
    assert.equal(await page.locator('[data-library-cover] > .cover').count(), 0);
    await page.evaluate(() => go('Library'));
    const covers = page.locator('main .grid [data-library-cover] > .cover');
    const shot = async (name) => {
      if (!process.env.VIBE_CAPTURE) return;
      await page.evaluate(() => document.fonts.ready);
      await page.screenshot({
        path: path.join(process.env.VIBE_CAPTURE, path.basename(root) + '-' + name + '.png'),
      });
    };
    await shot('Library');
    assert.equal(await covers.count(), titles.length);
    assert.equal(await page.locator('[data-v=g0] .fav').count(), 1);
    assert.equal(await page.locator('[data-v=g4] .dt-stack').count(), 1);
    assert.equal(await page.locator('.grid .dt-count').innerText(), '2 discs');
    for (const layout of ['Grid', 'Posters', 'Pages', 'Row', 'Cover flow']) {
      await page.evaluate((layout) => {
        P.layout = layout;
        render();
      }, layout);
      const geometry = await covers.evaluateAll((items) =>
        items.map((p) => {
          const button = p.closest('button');
          return {
            ratio: p.offsetWidth / p.offsetHeight,
            fits: p.offsetWidth <= button.clientWidth && button.scrollWidth <= button.clientWidth + 1,
          };
        })
      );
      assert.equal(geometry.length, titles.length);
      for (const [index, ratio] of [0.72, 1, 1.43, 0.62, 1.14, 0.79].entries())
        assert.ok(Math.abs(geometry[index].ratio - ratio) < 0.02, layout + ' ratio ' + index);
      assert.ok(
        geometry.every((v) => v.fits),
        layout + ' overflow'
      );
      if (layout === 'Cover flow') await shot('Flow');
    }
    await page.evaluate(() => {
      P.layout = 'Grid';
      P.meta.g2 = { art: '/media/test.png' };
      P.meta.g3 = { art: '/media/missing.png' };
      setLib({
        ...lib,
        games: [
          ...G,
          { ...G[0], id: 'app', kind: 'app' },
          { ...G[0], id: 'mystery', platform: 'Other' },
        ],
      });
      go('Library');
    });
    await page.locator('[data-v=g2] img.art').evaluate((img) => img.decode());
    assert.equal(
      await page.locator('[data-v=g2] img.art').evaluate((img) => getComputedStyle(img).objectFit),
      'contain'
    );
    const art = page.locator('[data-v=g2] .cover');
    assert.ok(await art.evaluate((el) => Math.abs(el.offsetWidth / el.offsetHeight - 0.75) < 0.01));
    assert.equal(await art.evaluate((el) => getComputedStyle(el).boxShadow), 'none');
    await page.locator('[data-v=g3] .monogram').waitFor();
    assert.equal(await page.locator('[data-v=g3] .monogram').textContent(), 'TI');
    assert.equal(await covers.count(), titles.length + 1);
    await page.locator('.grid .tile').first().focus();
    await page.keyboard.press('ArrowRight');
    assert.equal(await page.evaluate(() => document.activeElement.dataset.v), 'g1');
    await page.keyboard.press('ArrowDown');
    assert.equal(await page.evaluate(() => document.activeElement.dataset.v), 'g7');
    // Simulate the importer replacing a placeholder while its button is focused.
    await page.evaluate(() => {
      const picture = new Image();
      picture.className = 'art';
      picture.src = img('/media/wide.png');
      document.activeElement.querySelector('.monogram').replaceWith(picture);
      return picture.decode();
    });
    const focused = page.locator('.grid .tile:focus .cover');
    assert.ok(await focused.evaluate((el) => Math.abs(el.offsetWidth / el.offsetHeight - 2) < 0.02));
    assert.equal(await page.evaluate(() => document.activeElement.dataset.v), 'g7');
    await page.locator('.grid [data-v=g3]').focus();
    await page.evaluate(() => fakePad('right'));
    assert.equal(await page.evaluate(() => document.activeElement.dataset.v), 'g4');
    assert.equal(await focused.evaluate((el) => getComputedStyle(el).outlineStyle), 'solid');
    await page.evaluate(() => {
      window.receive({ tilePress: 'down' });
      window.receive({ tilePress: 'up' });
    });
    await page.locator('.dialog [data-a=display-start]').first().waitFor();
    await page.evaluate(() => fakePad('b'));
    assert.equal(await page.evaluate(() => document.activeElement.dataset.v), 'g4');
    assert.equal(await page.evaluate(() => testCalls.some((m) => m.op === 'play')), false);
    await page.setViewportSize({ width: 860, height: 620 });
    await page.evaluate(() => {
      P.screenPreset = 'Handheld';
      P.cols = 4;
      go('Library');
    });
    await shot('Handheld');
    assert.ok(await page.locator('main .grid').evaluate((el) => el.scrollWidth <= el.clientWidth + 1));
    // Check narrow tile sizes and every platform the UI can identify.
    await page.evaluate(() => {
      P.screenPreset = 'Standard';
      P.cols = 10;
      const games = Object.keys(marks).map((platform, n) => ({
        ...G[0],
        id: 'system' + n,
        platform,
        name: 'A long title with <test> & "quotes" ' + n,
        online: false,
      }));
      setLib({ ...lib, games });
      go('Library');
    });
    assert.equal(await covers.count(), await page.locator('.grid .tile').count());
    assert.equal(await page.locator('.grid test').count(), 0);
    assert.equal(
      await page.locator('[data-library-cover] > .cover .badge').count(),
      await covers.count()
    );
    assert.ok(
      await covers.evaluateAll((items) =>
        items.every(
          (p) =>
            p.offsetHeight > 0 && p.closest('button').scrollWidth <= p.closest('button').clientWidth + 1
        )
      )
    );
    await shot('Platforms');
    assert.deepEqual(errors, []);
    console.log(
      'PASS',
      path.basename(root),
      'cover proportions, art, fallback, grouping, focus and layouts'
    );
  } finally {
    await page.close();
  }
}

(async () => {
  const browser = await chromium.launch({
    headless: true,
    executablePath:
      process.env.EDGE_EXE ||
      path.join(process.env['ProgramFiles(x86)'], 'Microsoft/Edge/Application/msedge.exe'),
  });
  try {
    if (process.env.VIBE_TEST_INSTALLED)
      return await check(browser, path.resolve(process.env.VIBE_TEST_INSTALLED));
    await check(browser, path.resolve(__dirname, '..'));
    const linux = path.resolve(__dirname, '../../Linux');
    if (fs.existsSync(path.join(linux, 'ui/hub.html'))) await check(browser, linux);
  } finally {
    await browser.close();
  }
})().catch((e) => {
  console.error(e);
  process.exitCode = 1;
});
