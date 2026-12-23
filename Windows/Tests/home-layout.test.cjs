// Local front-end test for both builds. No real profiles, network or native launches.
'use strict';
const fs = require('node:fs');
const path = require('node:path');
const assert = require('node:assert/strict');
const { chromium } = require('playwright');
const { library, owner, installBridge } = require('./bridge.cjs');

async function check(browser, os) {
  const ui = process.env.VIBE_TEST_INSTALLED
    ? path.resolve(process.env.VIBE_TEST_INSTALLED, 'ui')
    : path.resolve(__dirname, '../..', os, 'ui');
  const origin = 'https://home.test.invalid';
  const page = await browser.newPage({
    viewport: { width: 1280, height: 720 },
    reducedMotion: 'reduce',
  });
  page.setDefaultTimeout(4000);
  const errors = [];
  page.on('pageerror', (error) => {
    errors.push(error.message);
    console.error(error.message);
  });
  await page.route('**/*', (route) => {
    const url = new URL(route.request().url());
    const file = path.resolve(ui, '.' + url.pathname);
    return url.origin === origin && file.startsWith(ui + path.sep) && fs.existsSync(file)
      ? route.fulfill({ path: file })
      : route.abort();
  });
  const lib = library('ready');
  lib.systems = [
    'Game Boy',
    'GameCube',
    'Nintendo 64',
    'PlayStation',
    'Switch',
    'Xbox Series X|S',
    'Xbox One',
    'Xbox 360',
    'Wii',
    'Wii U',
    'SNES',
    'PlayStation 2',
    'PSP',
  ];
  const names = [
    'Moon Garden',
    'The Last Lighthouse on Nightfall Island',
    'Summit Run',
    'Nova Signal',
    'Saltwater',
    'Windward',
    'After Hours',
    'Coastal Drive',
    'Summer Circuit',
    'Solar Rush',
    'Daybreak',
    'Starlight Express',
    'Skyline',
  ];
  lib.games = lib.systems.map((platform, i) => ({
    ...lib.games[0],
    id: 'g' + i,
    platform,
    name: names[i],
    path: names[i] + '.test',
  }));
  const player = {
    id: owner,
    name: 'Nova',
    color: '#c3a0ff',
    autoCovers: false,
    mediaBrowser: 'Built-in',
    log: names
      .slice(0, 4)
      .map((name, i) => ({
        id: 'g' + i,
        name,
        seconds: 600,
        begin: Date.now() - 3600000 * (i * 12 + 1),
      })),
  };
  if (os === 'Linux') await page.addInitScript(() => (window.webkit = { messageHandlers: {} }));
  await page.addInitScript(installBridge, {
    init: {
      roster: [player],
      version: fs.readFileSync(path.join(ui, '../VERSION'), 'utf8').trim(),
      guideKey: true,
      settings: {},
      full: true,
    },
    entry: {
      players: { current: owner, players: [player] },
      library: lib,
      running: [],
      grayjay: os === 'Windows',
    },
    checkpoint: {},
  });
  await page.goto(origin + '/hub.html');
  await page.locator('.player-card').first().click();
  await page.waitForSelector('.landing');
  const get = (fn, arg) => page.evaluate(fn, arg);
  const pad = (key) => get((k) => fakePad(k), key);
  const snap = async (name) => {
    if (process.env.VIBE_CAPTURE) {
      await get(() => document.fonts.ready);
      await page.screenshot({ path: path.join(process.env.VIBE_CAPTURE, os + '-' + name + '.png') });
    }
  };
  const order = () => get(() => $$('.landing section').map((s) => s.dataset.homeRow));
  const defaults = ['resume', 'quick', 'platforms', 'media'];
  assert.deepEqual(await order(), defaults);
  await get(() => {
    P.dock = [P.services[1].id];
    lastPad = true;
    document.body.classList.add('padmode');
    status({ family: 'xbox', connected: true, network: true, pc: -1 });
    render(true);
  });
  for (const [width, height, preset] of [
    [1280, 720, 'Standard'],
    [1280, 720, 'TV'],
    [1920, 1080, 'TV'],
    [3840, 2160, 'TV'],
    [1366, 768, 'TV'],
    [1920, 1080, 'Standard'],
    [1366, 768, 'Standard'],
    [1024, 768, 'Standard'],
    [800, 600, 'Handheld'],
    [1280, 800, 'Handheld'],
  ]) {
    await page.setViewportSize({ width, height });
    await page.waitForTimeout(155);
    await get((preset) => {
      P.screenPreset = preset;
      render(true);
    }, preset);
    const dims = await get(() => {
      const platform = $('.platform'),
        app = $('.media .tile');
      return {
        overflow: $main.scrollHeight - $main.clientHeight,
        width: $main.scrollWidth - $main.clientWidth,
        top: $('.resume-card').getBoundingClientRect().top,
        end: app.getBoundingClientRect().bottom,
        footer: $('footer').getBoundingClientRect().top,
        single: $$('.platform').every((b) => b.offsetTop === platform.offsetTop),
        rail: platform.parentElement.scrollWidth > platform.parentElement.clientWidth,
      };
    });
    console.log(os, width, preset, JSON.stringify(dims));
    assert(dims.single && dims.rail);
    if (width === 1280 || width === 800) await snap(preset + '-' + width);
    assert(dims.width <= 1);
    assert(dims.overflow <= 1 && dims.end <= dims.footer);
  }
  await page.setViewportSize({ width: 1280, height: 720 });
  await page.waitForTimeout(160);
  await get(() => {
    P.screenPreset = 'Standard';
    render(true);
  });
  const customize = page.locator('.landing [data-a=home-edit]').first();
  await customize.click();
  await snap('Customize');
  await pad('b');
  await exercise(page, get, pad, order, defaults, os);
  assert.deepEqual(errors, []);
  await page.close();
}
async function exercise(page, get, pad, order, defaults, os) {
  const locator = (sel) => page.locator(sel);
  const focused = () =>
    get(() => [
      document.activeElement.closest('section')?.dataset.homeRow,
      document.activeElement.dataset.a,
      document.activeElement.dataset.v,
    ]);
  const first = (group) => locator('.' + group + ' .track > button').first();
  const open = () => locator('.landing [data-a=home-edit]').first().click();
  const command = (name, id) =>
    locator('.dialog [data-a=home-' + name + ']' + (id ? '[data-v="' + id + '"]' : ''));
  const modal = () => get(() => (window.document.querySelector('#overlay').hidden ? '' : modal));
  const heading = locator('.quick h2');
  await heading.click({ button: 'right' });
  assert.equal(await modal(), 'homeEditor');
  await pad('b');
  await heading.click({ delay: 660 });
  assert.equal(await modal(), 'homeEditor');
  await pad('b');
  const appCount = await get(() => P.services.length);
  const app = await get(() => P.services[1].id);
  await get(() => {
    focusItem($('.resume-card'));
  });
  await pad('down');
  assert.equal((await focused())[0], 'quick');
  await pad('down');
  assert.equal((await focused())[0], 'platforms');
  await page.keyboard.press('End');
  const last = await focused();
  const platform = last[2];
  assert.equal(last[0], 'platforms');
  assert.equal(await get(() => document.activeElement === $('.console-grid').lastElementChild), true);
  assert(await get(() => $('.console-grid').scrollLeft > 0 && !$('.quick .track').scrollLeft));
  await pad('down');
  assert.equal((await focused())[0], 'media');
  await pad('up');
  assert.deepEqual(await focused(), last);
  await get(() => render());
  assert.deepEqual(await focused(), last);
  await pad('a');
  assert.deepEqual(await get(() => [tab, filter]), ['Library', platform]);
  await pad('b');
  assert.deepEqual(await focused(), last);
  await page.keyboard.press('Home');
  assert.equal(await get(() => $('.console-grid').scrollLeft), 0);
  await locator('.platform').first().hover();
  await page.mouse.wheel(0, 130);
  await page.waitForFunction(() => document.querySelector('.console-grid').scrollLeft > 0);
  await first('media').focus();
  await pad('right');
  await get(() => render());
  assert.deepEqual(await focused(), ['media', 'media-open', app]);
  await pad('y');
  assert.equal(await modal(), 'mediaOptions');
  await pad('b');
  assert.deepEqual(await focused(), ['media', 'media-open', app]);
  await pad('x');
  assert.equal(await get((app) => P.dock.includes(app), app), false);
  assert.deepEqual(await focused(), ['media', 'media-open', app]);
  await pad('x');
  assert.deepEqual(await focused(), ['media', 'media-open', app]);
  if (os === 'Windows') {
    await page.keyboard.press('End');
    await pad('a');
    const call = await get(() => testCalls.filter((c) => c.op === 'openMedia').at(-1));
    assert.deepEqual([call.mode, call.serviceName, call.owner], ['Grayjay', 'Grayjay', owner]);
    await get(() => media.event({ mediaEvent: 'closed' }));
    await locator('.landing [data-a=media-choices]').click();
    assert.equal(await modal(), 'mediaChoices');
    await pad('b');
  }
  await open();
  await pad('down');
  assert.equal((await focused())[1], 'home-toggle');
  await pad('a');
  await pad('b');
  assert.deepEqual(await order(), defaults);
  assert.equal((await focused())[1], 'home-edit');
  await open();
  await command('up', 'media').click();
  await command('toggle', 'resume').click();
  await command('group', 'platforms').click();
  await command('toggle', 'Game Boy').click();
  await command('up', 'Nintendo 64').click();
  await command('group', 'media').click();
  await command('up', app).click();
  await get(() => {
    window.failOp = 'save';
  });
  await command('save').click();
  assert.equal(await modal(), 'homeEditor');
  assert.deepEqual(await order(), defaults);
  await get(() => {
    window.failOp = '';
  });
  await command('save').click();
  assert.deepEqual(await order(), ['quick', 'media', 'platforms']);
  assert.equal(await first('platforms').getAttribute('data-v'), 'Nintendo 64');
  assert.equal(await first('media').getAttribute('data-v'), app);
  assert.equal(await get(() => P.services.length), appCount);
  assert.deepEqual(await get(() => P.dock), [app]);
  const saved = await get(() => testCalls.filter((c) => c.op === 'save').at(-1).v);
  assert.equal(saved.id, owner);
  await get((row) => {
    useDb({ current: row.id, players: [row] });
    render(true);
  }, saved);
  assert.deepEqual(await order(), ['quick', 'media', 'platforms']);
  await open();
  await command('group', 'media').click();
  await command('reset').click();
  await command('group', 'rows').click();
  await command('reset').click();
  await command('save').click();
  assert.deepEqual(await order(), defaults);
  assert.notEqual(await first('media').getAttribute('data-v'), app);
  await open();
  await command('toggle', 'resume').dragTo(command('toggle', 'quick'));
  assert.equal(await locator('.home-item [role=checkbox]').first().getAttribute('data-v'), 'quick');
  await page.keyboard.press('Escape');
  assert.deepEqual(await order(), defaults);
  await get(() => {
    const extras = Array.from({ length: 12 }, (_, i) => ({
      ...P.services[0],
      id: 'media-extra-' + i,
      name: 'Extra ' + i,
    }));
    P.services.push(...extras);
    P.wall = '/media/test.png';
    render(true);
    focusItem($('.media .tile'));
  });
  await page.keyboard.press('End');
  assert(
    await get(
      () =>
        $('.media .track').scrollLeft > 0 &&
        $('.media .track').lastElementChild === document.activeElement &&
        !document.body.classList.contains('lounge') &&
        !$('.quick .track').scrollLeft
    )
  );
  await get(() => render());
  assert.equal((await focused())[2], 'media-extra-11');
  await open();
  await command('toggle', 'quick').click();
  await get(() => {
    window.deferOp = 'save';
    act('home-save');
    const reply = window.replyLater;
    window.deferOp = '';
    close();
    window.grayjayPlayer = '';
    useDb({ current: 'new', players: [{ id: 'new', name: 'Second', services: [] }] });
    setLib({ ...lib, games: [] });
    go('Home');
    reply(null);
  });
  assert.deepEqual(await order(), defaults);
  assert.equal(await get(() => P.homeLayout), undefined);
  assert.equal(await locator('.media [data-a=media-open]').count(), 0);
  assert.equal(await locator('.platforms [data-a=addmenu]').count(), 1);
  await first('quick').focus();
  await pad('down');
  assert.equal((await focused())[1], 'addmenu');
  await pad('down');
  assert.equal((await focused())[0], 'media');
  await pad('a');
  assert.equal(await modal(), os === 'Windows' ? 'mediaChoices' : 'mediaAdd');
  await pad('b');
  console.log(
    'PASS',
    os,
    'Home navigation, app options, layout changes, failed save, player isolation and empty rows'
  );
}
(async () => {
  const browser = await chromium.launch({
    headless: true,
    executablePath:
      process.env.EDGE_EXE ||
      (process.platform === 'win32'
        ? 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'
        : undefined),
  });
  try {
    for (const os of process.env.VIBE_TEST_INSTALLED ? ['Windows'] : ['Windows', 'Linux'])
      await check(browser, os);
  } finally {
    await browser.close();
  }
})().catch((err) => {
  console.error(err);
  process.exitCode = 1;
});
