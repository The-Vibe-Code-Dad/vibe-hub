// node Tests/credits.test.cjs — local UI only. No shell, accounts, sites or payments.
'use strict';
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const { chromium } = require(require.resolve('playwright', {paths: [__dirname, path.dirname(process.execPath)]}));
const root = path.resolve(__dirname, '..');
const catalog = require('../Hub/Credits.json');
const emulators = require('../ui/emulators.json').packages;
const groups = name => Object.keys(catalog).filter(id => catalog[id].group === name);
const read = file => fs.readFileSync(path.join(root, file), 'utf8');
const origin = 'https://vibe.local';

function checkCatalog() {
  assert.deepEqual(groups('bundled'), ['lucide','feather','roboto','linear','webview','sdl']);
  assert.equal(catalog.vibe.donate, 'https://thevibecodedad.com/donate');
  for (const [id,item] of Object.entries(catalog)) {
    if (id !== 'vibe') {
      for (const field of ['name','by','use','license','site','icon']) assert(item[field], id + '.' + field);
      assert(['bundled','optional'].includes(item.group));
      if (item.group === 'bundled') assert(item.notices.length && item.terms);
    }
    for (const url of [item.site,item.terms,item.donate].filter(Boolean)) {
      const u = new URL(url);
      assert.equal(u.protocol, 'https:');
      assert(!u.username && !u.password && !u.port && !u.search);
    }
    for (const file of item.notices || []) {
      if (file === 'README-SDL.txt' && !fs.existsSync(path.join(root,'native',file))) continue;
      assert(read(file === 'README-SDL.txt' ? 'native/'+file : file).trim().length);
    }
  }
  for (const id of ['grayjay','plugins','cores','dolphin','retroarch',...Object.keys(emulators.portable || {})]) {
    assert(groups('optional').includes(id.toLowerCase()), id);
  }
  for (const core of Object.values(emulators.cores)) assert(read('ui/Libretro-cores.txt').includes(core.name),core.name);
  assert(!catalog.grayjay.donate && !catalog.plugins.donate && !catalog.webview.donate);
  assert.deepEqual(catalog.webview.notices, ['ui/WebView2-LICENSE.txt','ui/WebView2-NOTICE.txt']);
}

function installBridge({projects, version}) {
  const player = {id:'demo',name:'Demo',face:0,dock:[]};
  const library = {games:[],apps:[],warnings:[],systems:[],checks:{},cfg:{
    players:{},overrides:{},sources:[],launchers:[],labels:{},manual:[],setupVersion:1
  }};
  const replies = {
    init:{roster:[player],version,launchFull:true,full:true},
    enterProfile:{players:{current:player.id,players:[player]},running:[],library},
    credits:projects, mediaBrowsers:{installed:[]}, resumeMeta:{}, integrate:{saved:[]}
  };
  window.calls = [];
  let receive;
  window.send = data => receive({data: structuredClone(data)});
  window.chrome.webview = {
    addEventListener(event, cb) { if (event === 'message') receive = cb; },
    postMessage(msg) {
      calls.push(msg);
      const response = msg.op === 'creditNotices' ? '<b>Notice</b>\n' + 'Long line of text.\n'.repeat(90) : replies[msg.op];
      const reply = () => send({id: msg.id, response, error: window.fail === msg.op ? 'Unavailable' : ''});
      if (window.delay === msg.op) window.finish = reply;
      else queueMicrotask(reply);
    }
  };
}

async function test(browser, width, height) {
  const page = await browser.newPage({viewport:{width,height}, reducedMotion:'reduce', serviceWorkers:'block'});
  const errors = [], requests = [];
  page.on('pageerror', error => errors.push(error.message));
  await page.route('**/*', route => {
    const url = new URL(route.request().url());
    if (url.origin !== origin) { requests.push(url.origin); return route.abort(); }
    const file = path.join(root,'ui',url.pathname);
    return file.startsWith(path.join(root,'ui')+path.sep) && fs.existsSync(file)
      ? route.fulfill({path:file}) : route.abort();
  });
  await page.addInitScript(installBridge, {projects:catalog, version:read('VERSION').trim()});
  page.setDefaultTimeout(4000);
  const pad = key => page.evaluate(k => {
    if (k === 'a') { send({tilePress:'down'}); send({tilePress:'up'}); }
    else send({key:k});
  },key);
  const key = value => page.keyboard.press(value);
  const focus = async selector => {
    const info = await page.evaluate(s => {
      const el = document.activeElement, r = el.getBoundingClientRect();
      return {match:el.matches(s), current:el.outerHTML.slice(0,130),
        visible:r.top >= 0 && r.bottom <= innerHeight + 1 && getComputedStyle(el).outlineStyle !== 'none'};
    },selector);
    assert(info.match && info.visible, selector+' at '+width+' got '+JSON.stringify(info));
  };
  const view = () => page.evaluate(() => modal);
  const links = () => page.evaluate(() => calls.filter(m => m.op === 'creditLink').map(m => [m.project,m.action]));
  const shot = async name => {
    if (process.env.CREDITS_SHOTS) await page.screenshot({path:path.join(process.env.CREDITS_SHOTS,name+width+'.png')});
  };
  try {
    await page.goto(origin+'/hub.html');
    await page.locator('.player-card[data-a=switch]').first().click();
    const opener = page.locator('header [data-a=settings]');
    await opener.focus();
    await pad('a');
    for (let i=0;i<6;i++) await pad('right');
    await focus('[data-v=About]');
    await pad('a'); await pad('down');
    await focus('[data-a=credit-open]');
    await shot('about');
    await page.evaluate(() => window.fail = 'credits');
    await pad('a'); await focus('[data-a=credit-open]');
    assert.match(await page.locator('.credit-about [role=status]').textContent(), /load project credits/);
    await page.evaluate(() => window.fail = '');
    await pad('a');
    await focus('[data-v=bundled]');
    await shot('list');
    assert.equal(await page.locator('.credit-project').count(), groups('bundled').length);
    for (const id of groups('bundled')) {
      await pad('down'); await focus(`.credit-project[data-v="${id}"]`);
    }
    for (let i=1;i<groups('bundled').length;i++) await pad('up');
    await focus('[data-v=lucide]'); await pad('a');
    await focus('[data-a=credit-notices]');
    await shot('detail');
    await pad('a'); await focus('.credit-text');
    assert.equal(await page.locator('.credit-text b').count(),0);
    await pad('down');
    assert(await page.locator('.credit-text').evaluate(el => el.scrollTop > 0));
    await key('Tab'); await focus('[data-a=back]'); await key('Shift+Tab'); await focus('.credit-text');
    await pad('b'); await focus('[data-a=credit-notices]');
    await page.evaluate(() => window.fail = 'creditNotices');
    await pad('a');
    assert.match(await page.locator('.credit-text').textContent(), /unavailable/);
    await page.evaluate(() => window.fail = '');
    await key('Escape'); await focus('[data-a=credit-notices]');
    await key('Escape'); await focus('.credit-project[data-v=lucide]');
    await pad('up'); await pad('rb'); await focus('[data-v=optional]');
    await shot('optional');
    assert.equal(await page.locator('.credit-project').count(), groups('optional').length);
    await pad('down'); await pad('a');
    await shot('grayjay');
    assert.equal(await page.locator('#dialog-title').innerText(),'Grayjay Desktop');
    assert.equal(await page.locator('[data-a=credit-donate]').count(),0);
    await pad('b'); await pad('down'); await key('Enter');
    assert.equal(await page.locator('#dialog-title').innerText(),'Grayjay plugins');
    await key('Escape'); await focus('.credit-project[data-v=plugins]');
    for (const id of groups('optional').slice(2)) {
      await pad('down'); await focus(`.credit-project[data-v="${id}"]`);
    }
    await key('Enter'); await key('Escape');
    await focus(`.credit-project[data-v="${groups('optional').at(-1)}"]`);
    await pad('lb'); await focus('[data-v=bundled]');
    assert.deepEqual(await links(),[]);
    await pad('up'); await focus('[data-a=credit-site]');
    await pad('right'); await focus('[data-a=credit-donate]');
    await pad('a');
    assert.deepEqual(await links(),[['vibe','donate']]);
    await focus('[data-a=credit-donate]');
    await key('ArrowDown'); await key('ArrowDown'); await key('Enter');
    await key('ArrowDown'); await key('Enter');
    await key('ArrowDown'); await key('Enter');
    await key('ArrowDown'); await focus('[data-a=credit-donate]');
    await page.evaluate(() => window.fail = 'creditLink');
    await key('Enter'); await focus('[data-a=credit-donate]');
    assert.match(await page.locator('#toast').innerText(),/default browser/);
    assert.deepEqual(await links(),[['vibe','donate'],['lucide','site'],['lucide','terms'],['lucide','donate']]);
    await key('Escape'); await key('Escape'); await focus('[data-a=credit-open]');
    await key('Escape'); await focus('header [data-a=settings]');
    await key('Enter'); await key('ArrowLeft'); await focus('[data-v=System]');
    await key('ArrowRight'); await key('Enter'); await key('ArrowDown'); await focus('[data-a=credit-open]');
    await key('Enter');
    assert.equal(await view(),'credits');
    await key('ArrowDown'); await key('Enter');
    await page.evaluate(() => window.delay = 'creditNotices');
    await key('Enter'); await key('Escape'); await page.evaluate(() => window.finish());
    assert.equal(await view(),'creditDetail');
    await key('Escape'); await key('Escape');
    await page.evaluate(() => { window.delay = 'credits'; window.fail = ''; });
    await key('Enter'); await key('Escape'); await page.evaluate(() => window.finish());
    assert.equal(await view(),'');
    await focus('header [data-a=settings]');
    await key('Enter'); await key('ArrowDown'); await page.evaluate(() => window.delay = '');
    await key('Enter');
    for (const group of ['bundled','optional']) {
      await page.locator(`[data-a=credit-group][data-v="${group}"]`).click();
      for (const id of groups(group)) {
        await page.locator(`.credit-project[data-v="${id}"]`).click();
        const item = catalog[id];
        const detail = await page.locator('.credit-detail').innerText();
        for (const field of ['by','use','license']) assert(detail.includes(item[field]), id+' '+field);
        for (const action of ['site','terms','donate','notices']) {
          assert.equal(await page.locator(`[data-a="credit-${action}"]`).count(), Number(!!item[action]), id+' '+action);
        }
        await key('Escape');
      }
    }
    assert.equal((await links()).length,4);
    assert.deepEqual(requests,[]);
    assert.deepEqual(errors,[]);
    console.log(width+'×'+height+' credits navigation, notice scrolling, links, refusal and return passed');
  } catch (error) {
    await shot('failure');
    console.error(errors, await page.locator('#toast').textContent());
    throw error;
  } finally { await page.close(); }
}

(async () => {
  checkCatalog();
  const browser = await chromium.launch({headless:true, executablePath:process.env.EDGE_EXE ||
    path.join(process.env['ProgramFiles(x86)'],'Microsoft/Edge/Application/msedge.exe'),
    args:['--disable-background-networking','--disable-gpu']});
  try {
    for (const [w,h] of [[1280,720],[640,480]]) await test(browser,w,h);
  } finally { await browser.close(); }
})().catch(e => {console.error(e); process.exitCode=1;});
