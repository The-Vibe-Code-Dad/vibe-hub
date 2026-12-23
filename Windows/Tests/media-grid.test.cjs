const { chromium } = require('playwright'),
  assert = require('node:assert/strict'),
  path = require('node:path'),
  fs = require('node:fs');
const linux = process.argv.includes('linux'),
  ui = path.resolve(process.env.VIBE_SOURCE || path.join(__dirname, linux ? '../../Linux' : '..'), 'ui');
const errors = [];
let browser;
(async () => {
  browser = await chromium.launch({
    executablePath: 'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe',
    headless: true,
  });
  const ctx = await browser.newContext({ viewport: { width: 1366, height: 768 }, hasTouch: true });
  const page = await ctx.newPage();
  page.on('pageerror', (e) => {
    errors.push(e);
    console.error(e.stack);
  });
  await page.route('**/*', (r) => {
    const url = new URL(r.request().url());
    if (url.origin !== 'https://vibe.local') return r.abort();
    const local = path.join(ui, path.basename(url.pathname));
    if (!fs.existsSync(local)) return r.abort();
    return r.fulfill({ path: local });
  });
  await page.addInitScript((linux) => {
    window.ops = [];
    if (linux) window.webkit = { messageHandlers: {} };
    let recv;
    window.chrome.webview = {
      addEventListener: (event, cb) => (recv = cb),
      postMessage: (msg) => {
        ops.push(msg);
        if (msg.op === 'init') return;
        let response =
          msg.op === 'mediaBrowsers'
            ? { installed: ['Brave', 'Edge'], external: true }
            : msg.op === 'openMedia'
              ? { engine: msg.mode === 'Grayjay' ? 'Grayjay' : 'Built-in' }
              : msg.op === 'inputs'
                ? []
                : {};
        if (msg.op === 'grayjayVersion') response = { installed: 25, latest: 25 };
        if (msg.op === 'grayjaySources') response = ['https://rumble.com/'];
        if (msg.op === 'openMedia' && msg.mode === 'Jellyfin')
          response = window.hasPlayer ? { engine: 'Jellyfin Media Player' } : { missing: true };
        const error = msg.op === 'save' && window.failSave ? 'Test save failed' : null;
        setTimeout(() => recv({ data: { id: msg.id, response, error } }), 0);
      },
    };
  }, linux);
  await page.goto('https://vibe.local/hub.html');
  await page.evaluate(() => {
    window.profileScope = 'one';
    setLib({ cfg: { setupVersion: 1 }, games: [], systems: [] });
    useDb({
      current: 'one',
      players: [{ id: 'one', name: 'Nova', color: '#c3a0ff', mediaBrowser: 'Built-in' }],
    });
    document.body.classList.remove('picking');
    lastPad = true;
    document.body.classList.add('padmode');
    go('Media');
    status({ family: 'xbox', network: true, pc: 86, connected: true });
  });
  const wait = (ms) => page.waitForTimeout(ms),
    get = (fn) => page.evaluate(fn),
    main = page.locator('main'),
    tile = main.locator('[data-a="media-open"]'),
    box = page.locator('.dialog'),
    action = (a) => box.locator('[data-a="' + a + '"]'),
    snap = async (file) => {
      await wait(280);
      await page.screenshot({
        path: path.join(
          process.env.VIBE_CAPTURE || require('node:os').tmpdir(),
          'vibe-test-' + file + '.png'
        ),
      });
    };
  await page.evaluate(() => document.fonts.ready);
  const chooser = main.locator('[data-a=media-choices]'),
    toggle = (name) => box.getByRole('checkbox', { name, exact: true });
  const saveChoices = async () => {
    await action('media-apply').click();
    await wait(150);
  };
  if (linux) {
    assert.deepEqual(await get(() => P.services.map((s) => s.name)), [
      'Netflix',
      'YouTube',
      'Disney+',
      'Prime Video',
      'Spotify',
      'Twitch',
    ]);
    assert.equal(await tile.count(), 6);
    assert.equal(await chooser.count(), 0);
    await tile.nth(1).click({ button: 'right' });
    await action('media-manage').click();
    assert.equal(await action('media-inputs').count(), 0);
    await get(() => {
      close();
      ops.length = 0;
      go('Media');
    });
    await snap('linux');
    console.log('PASS Linux default grid and platform-specific options');
  } else {
    assert.equal(await main.locator('button').count(), 6);
    assert.equal(await tile.count(), 4);
    const starters = ['YouTube', 'Spotify', 'Plex', 'Twitch'];
    const names = () => get(() => P.services.map((x) => x.name));
    assert.deepEqual(await names(), starters);
    assert.equal(await get(() => $('.stream-grid').textContent.includes('www.')), false);
    assert.equal(await get(() => document.activeElement.dataset.a), 'media-open');
    if (!linux)
      await get(() => {
        window.grayjayPlayer = P.id;
        media.init();
        render(true);
      });
    starters.push('Grayjay');
    assert.deepEqual(await names(), starters);
    assert.equal(await main.locator('[data-a=media-tvOpen]').count(), 0);
    await snap(linux ? 'linux' : 'media');
    await tile.nth(1).click({ button: 'right' });
    await snap('options');
    assert.equal(await get(() => modal), 'mediaOptions');
    await action('media-manage').click();
    await snap('manage');
    assert.equal(await get(() => modal), 'mediaManage');
    assert.equal(await action('media-inputs').count(), linux ? 0 : 1);
    await page.keyboard.press('Escape');
    await page.keyboard.press('Escape');
    for (const [width, height, preset] of [
      [1280, 720, 'TV'],
      [860, 550, 'Handheld'],
      [1920, 1080, 'Standard'],
      [740, 460, 'Standard'],
    ]) {
      await page.setViewportSize({ width, height });
      await wait(165);
      await page.evaluate((p) => {
        P.screenPreset = p;
        render(true);
      }, preset);
      assert(await get(() => $('main').scrollHeight <= $('main').clientHeight + 1));
      await snap('screen-' + width);
      console.log(
        width,
        await get(() => [
          document.body.scrollWidth,
          $('main').scrollWidth,
          $('main').scrollHeight - $('main').clientHeight,
          $('header').scrollWidth,
          $('footer').scrollWidth,
        ])
      );
    }
    await page.setViewportSize({ width: 1366, height: 768 });
    await wait(220);
    if (!linux)
      await get(() => {
        window.grayjayPlayer = P.id;
        media.init();
        render(true);
      });
    const category = (name) => action('media-category').filter({ hasText: name }).click();
    const padKey = (k) => page.evaluate((k) => control(k), k);
    await tile.first().focus();
    await padKey('up');
    assert.equal(await get(() => document.activeElement.dataset.a), 'media-choices');
    await padKey('a');
    await wait(300);
    assert.deepEqual(
      await box.getByRole('checkbox', { checked: true }).evaluateAll((bs) => bs.map((b) => b.ariaLabel)),
      starters
    );
    await snap('choices');
    if (!linux) {
      const catalog = await get(() => {
        const seen = new Set();
        for (let i = 0; i < 5; i++) {
          for (const b of document.querySelectorAll('.media-choice')) seen.add(b.ariaLabel);
          control('rb');
        }
        return [...seen];
      });
      assert.equal(catalog.length, 71);
      await padKey('lb');
      await padKey('down');
      for (let i = 0; i < 8; i++) await padKey('down');
      assert.equal(await get(() => document.activeElement.dataset.a), 'media-apply');
      await padKey('rb');
      assert.equal(await get(() => document.activeElement.dataset.v), '0');
    }
    await padKey('down');
    await padKey('a');
    assert.equal(await toggle('YouTube').getAttribute('aria-checked'), 'false');
    await padKey('b');
    assert.deepEqual(await names(), starters);
    await chooser.click();
    await padKey('rb');
    const anime = ['Crunchyroll', 'HIDIVE'];
    assert.deepEqual(
      await action('media-choice').evaluateAll((bs) => bs.slice(0, 2).map((b) => b.ariaLabel)),
      anime
    );
    for (const name of anime) assert.equal(await toggle(name).getAttribute('aria-checked'), 'false');
    await snap('anime');
    await padKey('down');
    await padKey('a');
    await padKey('right');
    await padKey('a');
    await category('Grayjay');
    assert.equal(await toggle('Crunchyroll').getAttribute('aria-checked'), 'true');
    assert.equal(await toggle('HIDIVE').count(), 0);
    await saveChoices();
    await get(() => {
      media.init();
      render(true);
    });
    assert.equal(await get(() => ops.filter((o) => o.op === 'openMedia').length), 0);
    assert.deepEqual((await names()).slice(starters.length).sort(), anime);
    assert.equal(await main.locator('.app-crunchyroll,.app-hidive').count(), 2);
    for (const name of anime) {
      await main.locator('[aria-label="Open ' + name + '"]').click();
      await wait(150);
      const opened = await get(() => ops.filter((o) => o.op === 'openMedia').at(-1));
      assert.equal(opened.mode, 'Built-in');
      assert.equal(new URL(opened.url).href, 'https://www.' + name.toLowerCase() + '.com/');
      await get(() => media.event({ mediaEvent: 'closed' }));
    }
    await chooser.click();
    await category('TV & movies');
    for (const name of anime) await toggle(name).click();
    await saveChoices();
    await get(() => {
      ops.length = 0;
      media.init();
      render(true);
    });
    assert.deepEqual(await names(), starters);
    console.log('PASS Crunchyroll and HIDIVE opt in, shared selection, website routes and removal');
    await chooser.click();
    for (const service of ['Hulu', 'Peacock', 'Paramount+', 'Netflix', 'Disney+', 'Prime Video'])
      await toggle(service).click();
    if (!linux) {
      await toggle('Jellyfin').click();
      await category('Grayjay');
      assert.equal(await action('media-choice').count(), 24);
      assert.match(await toggle('Rumble').innerText(), /Grayjay TV/);
      assert.match(await toggle('SoundCloud').innerText(), /Website/);
      await toggle('Rumble').click();
      await toggle('SoundCloud').click();
      await category('Music');
      assert.equal(await toggle('SoundCloud').getAttribute('aria-checked'), 'true');
      await category('Popular');
      assert.equal(await toggle('Paramount+').getAttribute('aria-checked'), 'true');
    }
    await saveChoices();
    assert.equal(await get(() => ops.filter((o) => o.op === 'openMedia').length), 0);
    await get(() => {
      media.init();
      render(true);
    });
    assert.equal(await tile.count(), linux ? 10 : 14);
    await snap('enabled');
    if (process.argv.includes('preview')) return;
    if (!linux) {
      await main.getByRole('button', { name: 'Open Grayjay' }).click();
      await wait(120);
      assert.equal(
        await get(() => ops.filter((o) => o.op === 'openMedia').at(-1).serviceName),
        'Grayjay'
      );
      assert.equal(await get(() => ops.filter((o) => o.op === 'openMedia').at(-1).mode), 'Grayjay');
      await get(() => media.event({ mediaEvent: 'closed' }));
      for (const [name, route] of [
        ['Hulu', 'Built-in'],
        ['Peacock', 'Built-in'],
        ['Paramount+', 'Built-in'],
        ['Rumble', 'Grayjay'],
        ['SoundCloud', 'Built-in'],
      ]) {
        await main.locator('[aria-label="Open ' + name + '"]').click();
        await wait(150);
        assert.equal(await get(() => ops.filter((o) => o.op === 'openMedia').at(-1).mode), route);
        await get(() => media.event({ mediaEvent: 'closed' }));
      }
    }
    const huluId = await get(() => {
      const h = P.services.find((s) => s.name === 'Hulu');
      P.dock.push(h.id);
      h.star = true;
      P.services.reverse();
      return h.id;
    });
    await chooser.click();
    await action('media-starter').click();
    await saveChoices();
    assert.deepEqual(await names(), starters);
    assert.equal(await get(() => P.inactiveServices.find((s) => s.name === 'Hulu').star), true);
    await chooser.click();
    await toggle('Hulu').click();
    await saveChoices();
    assert.equal(await get(() => P.services.find((s) => s.name === 'Hulu').id), huluId);
    assert(await get(() => P.dock.includes(P.services.find((s) => s.name === 'Hulu').id)));
    await chooser.click();
    await toggle('Hulu').click();
    await get(() => {
      window.failSave = true;
    });
    const failed = await get(() =>
      media.handle('apply').then(
        () => false,
        () => true
      )
    );
    assert(failed);
    assert((await names()).includes('Hulu'));
    assert.equal(await get(() => modal), 'mediaChoices');
    await get(() => {
      window.failSave = false;
      control('b');
    });
    if (!linux) {
      await chooser.click();
      await toggle('Kick').click();
      await saveChoices();
      await get(() => {
        const all = [...P.services, ...P.inactiveServices];
        P.services = [
          'Grayjay',
          'Netflix',
          'YouTube',
          'Disney+',
          'Prime Video',
          'Spotify',
          'Twitch',
          'Plex',
          'Kick',
        ].map((n) => all.find((s) => s.name === n));
        P.inactiveServices = [];
        P.dock = [P.services[0].id, P.services[7].id];
        delete P.mediaSelection;
        delete P.grayjayTileAdded;
        media.init();
        media.init();
        render(true);
      });
      assert.deepEqual(await names(), starters);
      assert.equal(await get(() => P.inactiveServices.length), 4);
      await chooser.click();
      await toggle('Grayjay').click();
      await saveChoices();
      await get(() => { media.init(); render(true); });
      assert(!(await names()).includes('Grayjay'));
      assert(await get(() => P.dock.includes(P.inactiveServices.find((x) => x.name === 'Grayjay').id)));
      await chooser.click();
      await toggle('Grayjay').click();
      await saveChoices();
      assert(await get(() => P.dock.includes(P.services.find((x) => x.name === 'Grayjay').id)));
    }
    // Exercise the previous six-app layout for tile, input and playback tests.
    await get(() => {
      const all = [...P.services, ...P.inactiveServices];
      P.services = ['Netflix', 'YouTube', 'Disney+', 'Prime Video', 'Spotify', 'Twitch'].map((n) =>
        all.find((s) => s.name === n)
      );
      P.inactiveServices = [];
      P.dock = [];
      window.grayjayPlayer = '';
      ops.length = 0;
      go('Media');
    });
    console.log('PASS starter apps, linked Grayjay TV tile, categories, cancel, routing, restore and reset');
  }
  const count = () => get(() => ops.filter((o) => o.op === 'openMedia').length);
  const focus = async () => {
    await tile.first().focus();
    await wait(45);
  };
  const pad = (phase) => page.evaluate((phase) => window.receive({ tilePress: phase }), phase);
  const check = async (state, n) => {
    await wait(80);
    assert.equal(await get(() => modal), state);
    assert.equal(await count(), n);
  };
  await check('', 0);
  await tile.first().click();
  await check('', 1);
  await tile.first().tap();
  await check('', 2);
  await focus();
  await page.keyboard.press('Enter');
  await check('', 3);
  await focus();
  await page.keyboard.press('Space');
  await check('', 4);
  await focus();
  await pad('down');
  await wait(80);
  await pad('up');
  await check('', 5);
  const cdp = await ctx.newCDPSession(page),
    touch = (type, x = 0, y = 0) =>
      cdp.send('Input.dispatchTouchEvent', {
        type: 'touch' + type,
        touchPoints: type === 'End' || type === 'Cancel' ? [] : [{ x, y }],
      });
  const b = await tile.first().boundingBox(),
    x = b.x + b.width * 0.5,
    y = b.y + b.height * 0.5;
  for (const [name, down, up] of [
    ['controller', () => pad('down'), () => pad('up')],
    ['key', () => page.keyboard.down('Enter'), () => page.keyboard.up('Enter')],
    ['space', () => page.keyboard.down('Space'), () => page.keyboard.up('Space')],
    [
      'pointer',
      async () => {
        await page.mouse.move(x, y);
        await page.mouse.down();
      },
      () => page.mouse.up(),
    ],
    ['touch', () => touch('Start', x, y), () => touch('End')],
  ]) {
    await focus();
    await down();
    await wait(700);
    await check('mediaOptions', 5);
    await up();
    await check('mediaOptions', 5);
    assert.equal(await box.locator('h2').innerText(), 'Netflix');
    await page.keyboard.press('Escape');
    await check('', 5);
    console.log(name, 'hold opened options, no launch');
  }
  await focus();
  await pad('down');
  await pad('cancel');
  await wait(630);
  await check('', 5);
  await page.mouse.move(x, y);
  await page.mouse.down();
  await page.mouse.move(x + 40, y);
  await wait(600);
  await page.mouse.up();
  await check('', 5);
  await focus();
  await page.keyboard.press('y');
  await check('mediaOptions', 5);
  await action('media-pin').click();
  await check('', 5);
  assert(await get(() => P.dock.includes(P.services[0].id)));
  await tile.first().click({ button: 'right' });
  await action('media-edit').click();
  await check('mediaEdit', 5);
  await page.keyboard.press('Escape');
  await action('media-enhance').click();
  await action('media-toggle').first().waitFor({ timeout: 2000 });
  await page.keyboard.press('Escape');
  await action('media-manage').click();
  await action('display-order').click();
  await check('arrange', 5);
  await page.keyboard.press('Escape');
  await get(() => {
    close();
    go('Media');
  });
  await tile.first().click({ button: 'right' });
  await action('media-star').click();
  await check('', 5);
  await tile.first().click({ button: 'right' });
  await action('media-manage').click();
  await action('media-stars').click();
  await check('', 5);
  assert.equal(await tile.count(), 1);
  await tile.first().click({ button: 'right' });
  await action('media-star').click();
  await check('', 5);
  await main.locator('[data-a=media-stars]').click();
  assert.equal(await tile.count(), 6);
  await tile.first().click({ button: 'right' });
  await action('media-add').click();
  await action('media-custom').click();
  await box.locator('#stream-name').fill('My extraordinarily long <custom> name & HD');
  await box.locator('#stream-url').fill('https://example.test');
  await action('media-save').click();
  await check('', 5);
  assert.equal(await tile.count(), 7);
  await snap('custom');
  await get(() => {
    P.mediaBrowser = 'Ask every time';
    render();
  });
  await tile.nth(1).click();
  await check('mediaPick', 5);
  await page.keyboard.press('Escape');
  // Change just one service while it follows player defaults.
  const sw = (k) => box.locator('[role=switch][data-v="' + k + '"]');
  const state = async (k, on) =>
    sw(k)
      .and(box.locator('[aria-checked="' + on + '"]'))
      .waitFor({ timeout: 2500 });
  const settings = async (i) => {
    await tile.nth(i).click({ button: 'right' });
    await action('media-enhance').click();
    await sw('inherit').waitFor({ timeout: 2500 });
    assert.equal(await box.locator('[role=switch]:disabled').count(), 0);
  };
  const leave = async () => {
    await page.keyboard.press('Escape');
    await page.keyboard.press('Escape');
  };
  await get(() => {
    P.enhancements = { ads: true, bttv: true, skipIntro: true };
    P.mediaBrowser = 'Built-in';
  });
  await settings(1);
  await state('inherit', true);
  await state('ads', true);
  assert.equal(
    (await sw('bttv').count()) + (await sw('chapters').count()) + (await sw('skipIntro').count()),
    0
  );
  assert.equal(await box.locator('h3').innerText(), 'Extras · 1 on');
  await sw('sponsor').click();
  await state('inherit', false);
  await state('sponsor', true);
  await state('chapters', false);
  assert.equal(await get(() => document.activeElement.dataset.v), 'sponsor');
  await sw('chapters').tap();
  await state('chapters', true);
  await sw('ads').focus();
  await pad('down');
  await pad('up');
  await state('ads', false);
  assert.equal(await box.locator('h3').innerText(), 'Extras · 2 on');
  assert.deepEqual(await get(() => P.enhancements), { ads: true, bttv: true, skipIntro: true });
  assert(await get(() => ops.filter((o) => o.op === 'save').at(-1).v.services[1].enhancements.chapters));
  await leave();
  await settings(1);
  await state('inherit', false);
  await state('chapters', true);
  await snap(linux ? 'linux-enhancements' : 'enhancements');
  await leave();
  await settings(5);
  await state('inherit', true);
  await state('bttv', true);
  await state('ads', true);
  assert.equal(await sw('sponsor').count(), 0);
  await leave();
  await tile.nth(1).click();
  await check('', 6);
  const extra = await get(() => ops.filter((o) => o.op === 'openMedia').at(-1).extras);
  assert.deepEqual(
    Object.keys(extra)
      .filter((k) => extra[k])
      .sort(),
    ['chapters', 'sponsor']
  );
  await settings(1);
  await sw('sponsor').press('Space');
  await state('sponsor', false);
  assert.equal(await sw('chapters').count(), 0);
  await sw('inherit').click();
  await state('inherit', true);
  await state('ads', true);
  assert(await get(() => !P.services[1].enhancements));
  await leave();
  await tile.nth(0).click({ button: 'right' });
  await action('media-manage').click();
  await action('media-settings').click();
  await state('bttv', true);
  await state('skipIntro', true);
  await sw('ads').click();
  await state('ads', false);
  assert.equal(await get(() => P.enhancements.ads), false);
  await page.keyboard.press('Escape');
  await settings(1);
  await state('inherit', true);
  await state('ads', false);
  await leave();
  console.log('PASS direct changes, inherited defaults, controller, launch flags and reset');
  if (!linux) {
    await get(() => {
      window.grayjayPlayer = P.id;
      media.init();
      media.init();
      render();
    });
    await chooser.click();
    await toggle('Grayjay').click();
    await toggle('Kick').click();
    await saveChoices();
    const list = await get(() => P.services.map((s) => s.name));
    assert.equal(list.filter((n) => n === 'Kick').length, 1);
    assert.equal(list.filter((n) => n === 'Grayjay').length, 1);
    await snap('grayjay-apps');
    await get(() => {
      version = '2.14.5';
      settings('Media');
    });
    await action('media-tvSettings').click();
    assert.equal(await get(() => modal), 'tvSettings');
    await state('chatOverlay', false);
    await state('automatic', true);
    await sw('chatOverlay').click();
    await state('chatOverlay', true);
    assert.equal(await get(() => P.grayjayOptions.chatOverlay), true);
    await snap('tv-settings');
    await sw('large').click();
    await state('large', true);
    const original = await get(() => P.enhancements);
    await sw('automatic').click();
    await state('automatic', false);
    assert.equal(await get(() => P.grayjayOptions.large), true);
    assert.deepEqual(await get(() => P.enhancements), original);
    await page.keyboard.press('Escape');
    await check('settings', 6);
    await action('media-webSettings').click();
    await state('bttv', true);
    await state('ads', false);
    await page.keyboard.press('Escape');
    await check('settings', 6);
    await action('media-tvUpdate').click();
    await wait(150);
    assert.match(await box.locator('#grayjay-status').textContent(), /Up to date/);
    await snap('media-settings');
    await action('media-tvSettings').click();
    await sw('automatic').click();
    await state('automatic', true);
    await get(() => {
      close();
      go('Media');
    });
    await main.locator('[aria-label="Open YouTube"]').click({ button: 'right' });
    await action('media-tvSettings').click();
    await state('large', true);
    await page.keyboard.press('Escape');
    await check('mediaOptions', 6);
    await page.keyboard.press('Escape');
    console.log('PASS separate Grayjay and website preferences from Settings and tile options');
    for (const name of ['YouTube', 'Twitch', 'Kick', 'Grayjay']) {
      await main.locator('[aria-label="Open ' + name + '"]').click();
      await wait(150);
      const route = await get(() => ops.filter((o) => o.op === 'openMedia').at(-1));
      assert.equal(route.mode, 'Grayjay');
      assert.equal(route.serviceName, name);
      assert.deepEqual(route.extras, {});
      await get(() => media.event({ mediaEvent: 'closed' }));
    }
    await get(() => media.fromGuide('preset:YouTube'));
    assert.equal(await get(() => ops.filter((o) => o.op === 'openMedia').at(-1).mode), 'Grayjay');
    await get(() => media.event({ mediaEvent: 'menu', host: 'YouTube' }));
    assert.equal(await get(() => document.activeElement.dataset.v), 'resume');
    await action('media-command').first().click();
    await wait(150);
    assert.equal(await get(() => modal), '');
    const calls = await get(() =>
      ops
        .filter((o) => ['dismiss', 'mediaCommand'].includes(o.op))
        .slice(-2)
        .map((o) => o.command || o.op)
    );
    assert.deepEqual(calls, ['dismiss', 'resume']);
    assert.equal(await get(() => ops.filter((o) => o.op === 'mediaCommand').at(-1).fromMenu), true);
    for (const name of ['YouTube', 'Twitch', 'Kick', 'Grayjay']) {
      await main.locator('[aria-label="Open ' + name + '"]').click();
      await wait(130);
      assert.equal(await get(() => ops.filter((o) => o.op === 'openMedia').at(-1).serviceName), name);
      assert.equal(await get(() => modal), '');
    }
    console.log(
      'PASS Return to player dismisses the menu before handing off focus and opening more Grayjay tiles'
    );
    await get(() => {
      media.event({ mediaEvent: 'closed' });
      P.mediaBrowser = 'Ask every time';
    });
    await main.locator('[aria-label="Open YouTube"]').click({ button: 'right' });
    await action('media-edit').click();
    assert.equal(await box.locator('#launchMode').inputValue(), 'Grayjay');
    await page.keyboard.press('Escape');
    await action('media-once').click();
    await wait(120);
    assert.equal(await get(() => modal), 'mediaPick');
    assert.equal(await box.locator('#rememberBrowser').count(), 0);
    await box.locator('[data-a="media-use"][data-v="Built-in"]').click();
    await wait(130);
    assert.equal(await get(() => ops.filter((o) => o.op === 'openMedia').at(-1).mode), 'Built-in');
    assert.equal(await get(() => ops.filter((o) => o.op === 'openMedia').at(-1).extras.ads), false);
    await get(() => {
      media.event({ mediaEvent: 'closed' });
      close();
      go('Media');
    });
    await main.locator('[aria-label="Open YouTube"]').click();
    await wait(130);
    assert.equal(await get(() => ops.filter((o) => o.op === 'openMedia').at(-1).mode), 'Grayjay');
    await get(() => media.event({ mediaEvent: 'closed' }));
    await get(() => {
      window.grayjayPlayer = '';
      P.mediaBrowser = 'Built-in';
    });
    await main.locator('[aria-label="Open YouTube"]').click();
    await wait(130);
    assert.equal(await get(() => ops.filter((o) => o.op === 'openMedia').at(-1).mode), 'Built-in');
    console.log('PASS Grayjay route per player, service, Guide, editor and browser override');
  }
  if (!linux) {
    const addMenu = async () => {
      await tile.first().click({ button: 'right' });
      await action('media-add').click();
    };
    await get(() => {
      media.event({ mediaEvent: 'closed' });
      P.services = P.services.filter((s) => !s.name.startsWith('My extraordinarily'));
      window.grayjayPlayer = P.id;
      go('Media');
    });
    await addMenu();
    await action('media-preset').filter({ hasText: 'Plex' }).click();
    await action('media-save').click();
    const plex = main.locator('[aria-label="Open Plex"]');
    await plex.waitFor();
    // Some local builds show a service wordmark. Verify it actually loaded.
    const expectName = async (tile, name) => {
      assert.equal(await tile.getAttribute('aria-label'), 'Open ' + name);
      const mark = tile.locator('img.service-mark');
      if (await mark.count()) {
        assert.equal(await mark.getAttribute('src'), name.toLowerCase() + '.svg');
        assert(await mark.evaluate(async (img) => {
          await img.decode();
          return img.naturalWidth > 0 && img.getBoundingClientRect().width > 0;
        }));
      } else assert((await tile.innerText()).includes(name));
    };
    await expectName(plex, 'Plex');
    await plex.click();
    await wait(150);
    assert.equal(
      await get(() => ops.filter((o) => o.op === 'openMedia').at(-1).url),
      'https://app.plex.tv/'
    );
    await get(() => {
      media.event({ mediaEvent: 'closed' });
      P.services.splice(
        P.services.findIndex((s) => s.name === 'Kick'),
        0,
        P.services.pop()
      );
      render();
    });
    await addMenu();
    await page.locator('#toast.show').waitFor({ state: 'hidden' });
    await snap('add-player');
    await action('media-addPlayer').click();
    const jelly = main.locator('[aria-label="Open Jellyfin"]');
    await jelly.waitFor();
    await get(() => {
      media.init();
      media.init();
      render();
    });
    assert.equal(await jelly.count(), 1);
    await page.locator('#toast.show').waitFor({ state: 'hidden' });
    await snap('players');
    await expectName(jelly, 'Jellyfin');
    await addMenu();
    assert.equal(await action('media-addPlayer').count(), 0);
    await get(() => close());
    const before = await count(),
      engines = await get(() => ops.filter((o) => o.op === 'mediaBrowsers').length);
    await jelly.click();
    await check('mediaPlayer', before + 1);
    assert.equal(await box.locator('input,select').count(), 0);
    assert.equal(await get(() => ops.filter((o) => o.op === 'mediaBrowsers').length), engines);
    assert.equal(await get(() => ops.some((o) => o.op === 'getJellyfin')), false);
    const request = await get(() => ops.filter((o) => o.op === 'openMedia').at(-1));
    assert.equal(request.mode, 'Jellyfin');
    assert.equal(request.url, undefined);
    await snap('player-missing');
    await get(() => {
      window.hasPlayer = true;
    });
    await action('media-open').click();
    await check('', before + 2);
    await get(() => media.event({ mediaEvent: 'menu' }));
    assert(!/undefined|Reload|browser/i.test(await box.innerText()));
    await get(() => {
      media.event({ mediaEvent: 'closed' });
      close();
    });
    await jelly.click({ button: 'right' });
    assert.equal((await action('media-once').count()) + (await action('media-enhance').count()), 0);
    await action('media-pin').click();
    // Wait for the native save acknowledgement before inspecting committed changes.
    await box.waitFor({ state: 'hidden' });
    assert(await get(() => P.dock.includes(P.services.find((s) => s.player === 'jellyfin').id)));
    await jelly.click({ button: 'right' });
    await action('media-remove').click();
    await action('media-delete').click();
    await box.waitFor({ state: 'hidden' });
    await get(() => {
      media.init();
      render();
    });
    assert.equal(await jelly.count(), 0);
    await addMenu();
    assert.equal(await action('media-addPlayer').count(), 1);
    await get(() => close());
    console.log(
      'PASS Plex label and launch, optional Jellyfin player, no server or browser, retry, controls, pin and removal'
    );
  }
  const beforeEmpty = await count();
  await get(() => {
    P.services = [];
    render();
  });
  await main.locator('[data-a=media-add]').click();
  await check('mediaAdd', beforeEmpty);
  assert.deepEqual(errors, []);
  console.log(linux ? 'linux' : 'windows', 'checks passed');
})()
  .catch((err) => {
    console.error(err);
    process.exitCode = 1;
  })
  .finally(() => browser?.close());
