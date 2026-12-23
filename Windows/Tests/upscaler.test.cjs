// Exercise both user interfaces against a synthetic library. Never start an emulator.
'use strict';
const path = require('node:path');
const fs = require('node:fs');
const assert = require('node:assert/strict');
const { chromium } = require('playwright');
const { installBridge, library, owner, id } = require('./bridge.cjs');

async function check(browser, root) {
  const ui = path.resolve(root, 'ui');
  const page = await browser.newPage({ viewport: { width: 1280, height: 720 }, serviceWorkers: 'block' });
  const errors = [];
  page.on('pageerror', e => errors.push(e.message));
  page.setDefaultTimeout(3500);
  const origin = 'https://upscaler.test.invalid';
  await page.route('**/*', route => {
    const url = new URL(route.request().url());
    const file = path.resolve(ui, '.' + url.pathname);
    if (url.origin !== origin || !file.startsWith(ui + path.sep) || !fs.existsSync(file)) return route.abort();
    return route.fulfill({ path: file });
  });
  try {
    const games = library('ready');
    Object.assign(games.games[0], { name: 'Skyline Circuit', platform: 'GameCube', path: 'Games/GameCube/Skyline Circuit.rvz' });
    games.cfg.players.GameCube = {exe: 'Dolphin.exe', args: '-b -e "{rom}"'};
    games.checks.GameCube = true;
    games.suggestions.GameCube = [{title:'Dolphin', installed:true, current:true, player:games.cfg.players.GameCube}];
    games.games.push({ ...games.games[0], id:'second', name:'Second game' });
    const player = { id: owner, name: 'Nova', face: 0, meta: { [id]: { notes:'Time trial' } } };
    await page.addInitScript(installBridge, {
      init: {roster:[player], version:'2.14.16', full:true, launchFull:true, nativeStates:true},
      entry: {players:{current:owner,players:[player]},running:[],library:games},checkpoint:{},
    });
    const pad = key => page.evaluate(key => {
      if (key === 'a') { window.receive({tilePress:'down'}); window.receive({tilePress:'up'}); }
      else window.fakePad(key);
    }, key);
    const focus = () => page.evaluate(() => document.activeElement.dataset.a + '/' + document.activeElement.dataset.v);
    const button = page.locator('.detail [data-a=upscaler]');
    const capture = async name => {
      if (process.env.VIBE_CAPTURE) {
        await page.evaluate(() => document.fonts.ready);
        await page.screenshot({animations:'disabled',path:path.join(process.env.VIBE_CAPTURE,name+'.png')});
      }
    };
    await page.goto(origin + '/hub.html');
    await page.locator('.player-card').first().click();
    await page.waitForSelector('.landing');
    await page.evaluate(id => { details(id); window.testCalls.length = 0; }, id);
    assert.equal(await focus(), 'play/' + id);
    await pad('up');
    if (await focus() !== 'upscaler/' + id) await pad('right');
    assert.equal(await focus(), 'upscaler/' + id);
    await pad('a');
    assert.equal(await focus(), 'setUpscale/default');
    await pad('down');
    assert.equal(await focus(), 'setUpscale/720');
    await pad('b');
    assert.equal(await focus(), 'upscaler/' + id);
    assert.equal(await page.evaluate(() => testCalls.filter(m => m.op === 'save').length), 0);
    await page.keyboard.press('Enter');
    await page.keyboard.press('ArrowDown');
    await page.keyboard.press('ArrowRight');
    assert.equal(await focus(), 'setUpscale/1080');
    await page.keyboard.press('Escape');
    assert.equal(await focus(), 'upscaler/' + id);
    await pad('a');
    await pad('down');
    await pad('down');
    await pad('right');
    assert.equal(await focus(), 'setUpscale/2160');
    await pad('a');
    await button.waitFor();
    assert.match(await button.innerText(), /4K/);
    assert.equal(await focus(), 'upscaler/' + id);
    await capture('details');
    await pad('a');
    assert.equal(await focus(), 'setUpscale/2160');
    assert.equal(await page.locator('[aria-pressed=true]:focus').count(), 1);
    assert(await page.evaluate(() => parseFloat(getComputedStyle(document.activeElement).outlineWidth) > 0));
    await capture('picker');
    assert.deepEqual(await page.locator('[data-a=setUpscale]').evaluateAll(items => items.map(i => i.dataset.v)),
      ['default','off','720','1080','1440','2160']);
    // A failed profile save leaves the last confirmed value selected.
    await page.evaluate(() => window.failOp = 'save');
    await page.locator('[data-a=setUpscale][data-v="720"]').click();
    await page.locator('#toast').filter({hasText:'not saved'}).waitFor();
    assert.equal(await page.evaluate(id => P.meta[id].upscaleTarget, id), '2160');
    await page.evaluate(() => window.failOp = '');
    await pad('b');
    const saved = await page.evaluate(() => testCalls.find(m => m.op === 'save').v);
    assert.deepEqual(saved.meta[id], { notes: 'Time trial', upscaleTarget: '2160' });
    assert.equal(saved.meta.second, undefined);
    await page.evaluate(({saved,id}) => {
      close();
      saved.emulatorUpscaling = false;
      useDb({current:saved.id,players:[saved]});
      details(id);
    }, {saved,id});
    assert.match(await button.innerText(), /4K/);
    await page.locator('.detail [data-a=play]').click();
    await page.waitForFunction(() => testCalls.some(m => m.op === 'play'));
    const play = await page.evaluate(() => testCalls.filter(m => m.op === 'play').at(-1));
    assert.equal(play.upscaleTarget, '2160');
    assert.equal(play.emulatorUpscaling, true);
    assert.equal(play.owner, owner);
    await page.evaluate(id => details(id), id);
    for (const v of ['720','1080','1440','off','default']) {
      await button.click();
      await page.locator('[data-a=setUpscale][data-v="' + v + '"]').click();
      await button.waitFor();
      const result = await page.evaluate(id => gameUpscaler.launch(byID[id]), id);
      assert.equal(result.emulatorUpscaling, !['off','default'].includes(v));
      assert.equal(result.upscaleTarget, result.emulatorUpscaling ? v : undefined);
    }
    assert.deepEqual(await page.evaluate(id => P.meta[id], id), { notes:'Time trial' });
    await page.evaluate(id => {
      close();
      window.profileScope = 'other';
      useDb({current:'other',players:[{id:'other',name:'Other'}]});
      details(id);
    }, id);
    assert.match(await button.innerText(), /Player default/);
    await page.setViewportSize({width:800,height:480});
    await button.click();
    await page.locator('[data-a=setUpscale][data-v="1440"]').click();
    await button.waitFor();
    assert.equal(await focus(), 'upscaler/' + id);
    assert.equal(await page.evaluate(() => dialog.scrollWidth > dialog.clientWidth + 1), false);
    await page.evaluate(id => {
      lib.cfg.overrides[id] = {exe:'other.exe',args:'"{rom}"'};
      details(id);
    }, id);
    assert.match(await button.innerText(), /Inactive/);
    assert.equal(await page.evaluate(id => gameUpscaler.launch(byID[id]).upscaleTarget, id), undefined);
    await page.evaluate(id => {
      lib.cfg.overrides[id] = {exe:'retroarch.exe',args:'-L "mupen64plus_next_libretro.dll" "{rom}"'};
      active[id] = { owner: P.id };
      details(id);
    }, id);
    await button.click();
    assert.match(await page.locator('.dialog').innerText(), /2880 × 2160 or 3840 × 2160/);
    assert.match(await page.locator('.dialog').innerText(), /Save and close/);
    await pad('b');
    await page.evaluate(id => { delete active[id]; },id);
    for (const kind of ['steam','app','pc']) {
      await page.evaluate(({id,kind}) => { byID[id].kind = kind; details(id); }, {id,kind});
      assert.equal(await button.count(), 0);
    }
    assert.deepEqual(errors, []);
    console.log('PASS', path.basename(root), 'Upscaler, keyboard, pad, Back, profile save and launch');
  } catch (e) {
    console.error(await page.evaluate(() => [document.activeElement.outerHTML.slice(0,180),document.querySelector('#toast').innerText]),errors);
    throw e;
  } finally { await page.close(); }
}

(async () => {
  const browser = await chromium.launch({ headless:true,
    args:['--disable-gpu','--disable-background-networking'],
    executablePath:process.env.EDGE_EXE || path.join(process.env['ProgramFiles(x86)'],'Microsoft/Edge/Application/msedge.exe') });
  const win = path.resolve(__dirname,'..');
  const roots = process.argv.length > 2 ? process.argv.slice(2) : [win,path.resolve(win,'../Linux')];
  try {
    for (const root of roots) if (fs.existsSync(path.join(root,'ui/hub.html'))) await check(browser, root);
  } finally { await browser.close(); }
})().catch(e => {console.error(e);process.exitCode=1;});
