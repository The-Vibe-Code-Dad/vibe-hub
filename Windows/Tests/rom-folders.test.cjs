'use strict';
const path = require('node:path');
const fs = require('node:fs');
const assert = require('node:assert/strict');
const { chromium } = require('playwright');
const { installBridge, library, owner } = require('./bridge.cjs');

async function test(browser, root) {
  const ui = path.resolve(root, 'ui');
  const origin = 'https://folder.test.invalid';
  const lib = library('ready');
  lib.romFolders = JSON.parse(fs.readFileSync(path.join(ui, 'rom-folders.json')));
  const consoles = ['PSP','PlayStation','PS Vita','PlayStation 2','PlayStation 3','PlayStation 4','PlayStation 5','Xbox','Xbox 360','Xbox One'];
  for (const sys of consoles) {
    assert.ok(lib.romFolders[sys].guide, sys);
    if (['PlayStation 5', 'Xbox One'].includes(sys))
      lib.suggestions[sys] = [{key:'example',title:lib.romFolders[sys].example,note:'Manual setup'}];
  }
  lib.suggestions.Genesis = [
    { key:'download', install:true, recommended:true, title:'RetroArch · Genesis Plus GX', note:'Optional core' },
    { key:'wrong', installed:true, title:'Other core', note:'Supported formats · SMS', player:{exe:'retroarch.exe',args:'-L wrong.dll "{rom}"'} },
    { key:'local', installed:true, title:'RetroArch · BlastEm', note:'Supported formats · GEN|MD', player:{exe:'retroarch.exe',args:'-L blastem.dll "{rom}"'} },
  ];
  lib.suggestions.PSP = [{key:'psptest',title:'PPSSPP',install:true,recommended:true,note:'GitHub · hrydgard/ppsspp'}];
  lib.games = ['Sega gen', 'megadrivejp', 'gb', 'genesis'].map((name, i) => ({
    ...lib.games[0], id: 'test' + i, name: 'Sample ' + i,
    platform: i === 2 ? 'Game Boy' : 'Genesis',
    path: '/roms/' + name + '/Fixture' + i + (i === 2 ? '.gb' : '.gen'),
  }));
  const page = await browser.newPage({ viewport: {width: 1280, height: 800}, serviceWorkers: 'block' });
  const errors = [];
  page.on('pageerror', e => { errors.push(e.message); console.error(e.message); });
  page.setDefaultTimeout(4000);
  await page.route('**/*', route => {
    const url = new URL(route.request().url());
    const file = path.join(ui, url.pathname);
    if (url.origin !== origin || !file.startsWith(ui + path.sep) || !fs.existsSync(file)) return route.abort();
    return route.fulfill({path: file});
  });
  try {
    const player = {id:owner, name:'Demo', face:0, dock:[], hidden:['test3']};
    if (path.basename(root) === 'Linux') await page.addInitScript(() => window.webkit = {});
    await page.addInitScript(installBridge, {
      init: {roster:[player],version:'2.14.15',launchFull:true,full:true,nativeStates:true},
      entry: {players:{current:owner,players:[player]},running:[],library:lib},checkpoint:{},
    });
    const pad = key => page.evaluate(key => {
      if (key === 'a') { window.receive({tilePress:'down'}); window.receive({tilePress:'up'}); }
      else window.fakePad(key);
    }, key);
    const focus = () => page.evaluate(() => document.activeElement.dataset.v);
    await page.goto(origin + '/hub.html');
    await page.locator('.player-card').first().click();
    await page.waitForSelector('.landing');
    await pad('rb');
    const button = page.locator('main [data-a=romMenu]');
    await button.focus();
    await page.keyboard.press('Enter');
    const genesis = page.locator('.dialog [data-a=romOpen][data-v=Genesis]');
    await genesis.waitFor();
    assert.equal(await page.locator('.dialog [data-a=romOpen]').count(), 2);
    assert.match(await genesis.innerText(), /2 titles/);
    assert.match(await genesis.innerText(), /Sega Genesis \(Mega Drive\)/);
    assert.match(await genesis.innerText(), /BlastEm · Installed/);
    assert.equal(await focus(), 'Game Boy');
    if (process.env.VIBE_CAPTURE) await page.screenshot({animations:'disabled',path:path.join(process.env.VIBE_CAPTURE,'first.png')});
    await pad('right');
    assert.equal(await focus(), 'Genesis');
    if (process.env.VIBE_CAPTURE) await page.screenshot({animations:'disabled',path:path.join(process.env.VIBE_CAPTURE,'folders-' + path.basename(root) + '.png')});
    await pad('a');
    await page.locator('main h1').filter({hasText:'Sega Genesis'}).waitFor();
    assert.equal(await page.locator('main .grid .tile').count(), 2);
    await pad('b');
    assert.equal(await focus(), 'Genesis');
    await page.keyboard.press('Escape');
    assert.equal(await button.evaluate(el => document.activeElement === el), true);
    await pad('a');
    await page.locator('.dialog [data-v=installLibrary]').click();
    const available = page.locator('.dialog [data-a=playerConfig]');
    assert.deepEqual(await available.evaluateAll(rows => rows.map(row => row.dataset.v)), ['Genesis','PSP']);
    assert.match(await available.first().innerText(), /Genesis Plus GX.*In library/);
    await available.last().focus();
    await pad('a');
    const install = page.locator('.dialog [data-a=installPlayer][data-v=psptest]');
    assert.equal(await install.isVisible(), true);
    assert.match(await install.innerText(), /Install & use/);
    assert.match(await page.locator('.dialog').innerText(), /hrydgard/);
    await pad('b');
    assert.equal(await focus(), 'PSP');
    await pad('b');
    assert.equal(await focus(), 'installLibrary');
    await page.locator('.dialog [data-v=consoles]').click();
    const systems = page.locator('.dialog [data-a=playerConfig]');
    assert.deepEqual(await systems.evaluateAll(buttons => buttons.map(b => b.dataset.v)), consoles);
    assert.match(await systems.nth(6).innerText(), /Catalog only · Kyty/);
    assert.match(await systems.nth(9).innerText(), /Catalog only · WinDurango/);
    await systems.nth(6).focus();
    await pad('a');
    assert.match(await page.locator('.dialog').innerText(), /homebrew/);
    await pad('b');
    assert.equal(await focus(), 'PlayStation 5');
    await pad('b');
    assert.equal(await focus(), 'consoles');
    await page.locator('.dialog [data-v=empty]').click();
    const info = page.locator('.dialog [data-v="Sega CD"]');
    await info.click();
    assert.match(await page.locator('.dialog').innerText(), /megacdjp/);
    assert.match(await page.locator('.dialog').innerText(), /\.chd/);
    await page.locator('.dialog [data-a=playerConfig]').click();
    await page.locator('#args').waitFor();
    await pad('b');
    assert.equal(await focus(), 'Sega CD');
    assert.match(await page.locator('.dialog').innerText(), /megacdjp/);
    await pad('b');
    assert.equal(await focus(), 'Sega CD');
    await pad('b');
    assert.equal(await focus(), 'empty');
    await pad('b');
    assert.equal(await button.evaluate(el => document.activeElement === el), true);
    const updated = structuredClone(lib);
    updated.games.push({...lib.games[0], id:'new-cart', name:'Another sample', path:'/roms/genesis/New.gen'});
    updated.games.push({...lib.games[0], id:'new-package', platform:'Switch 2', name:'Another system', path:'/roms/Switch 2/Demo.nup'});
    for (const op of ['add','scan']) {
      await page.evaluate(op => {
        window.deferOp = op;
        window.replyLater = null;
        void rescan(op);
      }, op);
      await page.waitForFunction(() => Boolean(window.replyLater));
      await page.evaluate(data => { window.deferOp = ''; window.replyLater(data); }, updated);
      const picks = page.locator('.dialog [data-a=playerConfig]');
      await picks.first().waitFor();
      assert.equal(await picks.count(), 3);
      if (op === 'add') assert.match(await picks.first().innerText(), /Genesis.*New/);
      assert.match(await page.locator('.dialog [data-v="Switch 2"]').innerText(), /No verified emulator/);
      const choice = page.locator('.dialog [data-v=Genesis]');
      assert.match(await choice.innerText(), /BlastEm · Installed/);
      await choice.focus();
      if (process.env.VIBE_CAPTURE) await page.screenshot({animations:'disabled',path:path.join(process.env.VIBE_CAPTURE,'picks-' + path.basename(root) + '.png')});
      await pad('a');
      await page.locator('[data-a=usePlayer][data-v=local]').waitFor();
      assert.equal(await focus(), 'local');
      await pad('b');
      assert.equal(await focus(), 'Genesis');
      await page.evaluate(() => close());
    }
    await page.evaluate(() => details('new-cart'));
    const suggested = page.locator('.detail [data-a=playerConfig]');
    assert.match(await suggested.innerText(), /Suggested emulator/);
    assert.match(await suggested.innerText(), /BlastEm/);
    await suggested.focus();
    await page.keyboard.press('Enter');
    await page.locator('[data-a=usePlayer][data-v=local]').waitFor();
    await page.keyboard.press('Escape');
    assert.equal(await suggested.evaluate(el => document.activeElement === el), true);
    await page.evaluate(() => {
      lib.cfg.overrides['new-cart'] = {exe:'Demo.exe',args:'"{rom}"'};
      details('new-cart');
    });
    assert.match(await page.locator('.detail [data-a=extra-health]').innerText(), /Game override/);
    assert.equal(await page.evaluate(() => window.testCalls.some(m => ['play','installPlayer','usePlayer'].includes(m.op))), false);
    await page.evaluate(() => settings('Emulators'));
    await page.locator('.dialog [data-v=installSettings]').click();
    await page.locator('.dialog [data-a=playerConfig][data-v=PSP]').click();
    await page.evaluate(() => { window.deferOp = 'installPlayer'; window.replyLater = null; });
    await install.focus();
    await page.keyboard.press('Enter');
    await page.waitForFunction(() => Boolean(window.replyLater));
    const request = await page.evaluate(() => window.testCalls.find(m => m.op === 'installPlayer'));
    assert.equal(request.system, 'PSP');
    assert.equal(request.key, 'psptest');
    assert.equal(request.url, undefined);
    await pad('b');
    await page.waitForFunction(() => window.testCalls.some(m => m.op === 'setup' && m.cmd === 'stopScan'));
    await page.evaluate(() => { window.deferOp = ''; window.replyLater(null); });
    await install.waitFor();
    await pad('b');
    assert.equal(await focus(), 'PSP');
    await pad('b');
    assert.equal(await focus(), 'installSettings');
    assert.equal(await page.evaluate(() => Boolean(lib.cfg.players.PSP)), false);
    assert.deepEqual(errors, []);
    console.log('PASS ROM folders, grouped names, player visibility, controller, keyboard and Back', path.basename(root));
  } finally { await page.close(); }
}
(async () => {
  const browser = await chromium.launch({
    headless:true, args:['--disable-gpu','--disable-background-networking'], executablePath:process.env.EDGE_EXE || path.join(process.env['ProgramFiles(x86)'],'Microsoft/Edge/Application/msedge.exe'),
  });
  try {
    if (process.env.VIBE_TEST_INSTALLED) return await test(browser, process.env.VIBE_TEST_INSTALLED);
    const win = path.resolve(__dirname, '..');
    await test(browser,win);
    const linux = path.resolve(win,'../Linux');
    if (fs.existsSync(path.join(linux,'ui/hub.html'))) await test(browser,linux);
  } finally { await browser.close(); }
})().catch(e => {console.error(e); process.exitCode=1;});
