// Run node Tests/tile-options.test.cjs . from the app source directory with Playwright and Edge.
'use strict';
const fs = require('node:fs');
const path = require('node:path');
const assert = require('node:assert/strict');
const { chromium } = require(require.resolve('playwright', {
  paths: [__dirname, process.cwd(), path.dirname(process.execPath)]
}));
const args = process.argv.slice(2);
const baseline = args.includes('--baseline');
const root = path.resolve(args.find(a => !a.startsWith('--')) ||
  path.join(__dirname, '..'));
const version = fs.readFileSync(path.join(root,'VERSION'),'utf8').trim();
const browserPath = process.env.EDGE_EXE ||
  path.join(process.env['ProgramFiles(x86)'] || 'C:/Program Files (x86)','Microsoft','Edge','Application','msedge.exe');
const origin = 'https://vibe-test.invalid';
const files = new Map();
for (const name of fs.readdirSync(path.join(root,'ui'))) {
  if (/^[\w.-]+\.(?:js|css|svg|woff2)$|^(?:guide|hub)\.html$/.test(name))
    files.set('/'+name, fs.readFileSync(path.join(root,'ui',name)));
}
const types = {html:'text/html', js:'text/javascript', css:'text/css', woff2:'font/woff2', svg:'image/svg+xml'};
const {owner,id,platform,candidate,library,guideState,installBridge}=require('./bridge.cjs');
(async()=>{
 const browser=await chromium.launch({headless:true,executablePath:browserPath,args:['--disable-background-networking','--disable-extensions','--no-first-run','--disable-gpu']});
 try{
  const c=await browser.newContext({viewport:{width:1280,height:720},hasTouch:true,serviceWorkers:'block',acceptDownloads:false});
  await c.route('**/*',route=>{
   const u=new URL(route.request().url());
   if(u.origin!==origin||!files.has(u.pathname))return route.abort();
   return route.fulfill({body:files.get(u.pathname),contentType:types[u.pathname.split('.').pop()]});
  });
  const page=await c.newPage();page.setDefaultTimeout(3500);
  const errors=[];page.on('pageerror',e=>{errors.push(e.message);console.log(e.message)});
  const p={id:owner,name:'Player',face:0,dock:['media-demo','tool'],services:[{id:'media-demo',name:'Demo Service',url:'https://example.invalid/',mode:'Built-in',browser:'Any',keys:'Standard',opened:1,symbol:'globe',color:'#9361ef'}]};
  const lib=library('ready');
  lib.games.push({...lib.games[0],id:'tool',name:'My App',platform:'Launchers',path:'C:\\Tools\\MyApp.exe',kind:'app'});
  lib.games.push({...lib.games[0],id:'auto',name:'Suggested App',platform:'Apps',path:'C:\\Tools\\Second.exe',kind:'app'});
  await page.addInitScript(installBridge,{init:{roster:[p],version,launchFull:true,full:true,nativeStates:true},entry:{players:{current:owner,players:[p]},running:[],library:lib},checkpoint:{}});
  await page.goto(origin+'/hub.html');await page.locator('.player-card[data-a="switch"]').first().click();
  const launchCount=()=>page.evaluate(()=>testCalls.filter(m=>['openMedia','play'].includes(m.op)).length);
  const btn=key=>page.locator('main button[data-v="'+key+'"]').first();
  const menu=page.locator('#dialog-title'),back=async()=>{await page.keyboard.press('Escape');await menu.waitFor({state:'hidden'})};
  const check=async title=>{await menu.waitFor();assert.equal((await menu.innerText()).trim(),title);assert.equal(await launchCount(),0)};
  const press=phase=>page.evaluate(phase=>window.receive({tilePress:phase}),phase);
  const popup=page.locator('#overlay[data-view=launchMenu]:visible .dialog');
  const end=page.locator('main [data-a=quickMore]');
  const opt=a=>popup.locator('[data-a="'+a+'"]');
  const pad=k=>page.evaluate(k=>window.fakePad(k),k);
  const order=()=>page.evaluate(()=>quickLaunch.tiles().map(b=>b.dataset.v));
  const active=()=>page.evaluate(()=>document.activeElement.dataset.a);
  const shown=async (choice=false)=>{
   await popup.waitFor();
   assert.deepEqual((await popup.locator(':scope > button').allTextContents()).map(t=>t.trim()),
     choice?['Add to Quick launch','Options']:['Move','Remove','Options']);
   const a=await page.locator('.quick-source').boundingBox(),box=await popup.boundingBox();
   assert.ok(Math.abs((a.x+a.width/2)-(box.x+box.width/2))<12);
   assert.ok(box.x>=0&&box.y>=0&&box.x+box.width<=page.viewportSize().width&&box.y+box.height<=page.viewportSize().height);
   assert.equal(await launchCount(),0)
  };
  const dismiss=async()=>{await page.keyboard.press('Escape');await popup.waitFor({state:'hidden'})};
  const openFull=async title=>{await shown();await opt('quickOptions').click();await check(title);await back()};
  const right=async key=>btn(key).click({button:'right'});
  await btn('tool').waitFor();
  const launch={id,owner,key:'pending',name:'Test disc',engine:'dolphin',opening:true,
    detached:true,needsCheck:true,begin:1,last:0,seconds:0};
  const event=(session,end=false)=>page.evaluate(d=>window.receive(d),{session,end});
  await event(launch);
  await btn(id).locator('.badge').waitFor();
  assert.equal((await btn(id).locator('.badge').innerText()).trim(),'Check Dolphin');
  await btn(id).click();await check('Check Dolphin');
  await page.locator('[data-a=clearDolphin]').click();await check('Clear failed launch?');
  await pad('b');await check('Check Dolphin');
  await page.locator('[data-a=cancelDolphin]').click();
  await menu.waitFor({state:'hidden'});
  assert.deepEqual(await page.evaluate(()=>testCalls.filter(m=>m.op==='stop').map(m=>[m.session,m.startup])),[['pending','cancel']]);
  await event(launch,true);
  assert.equal(await btn(id).locator('.badge').count(),0);
  assert.equal(await page.evaluate(()=>P.log.length),0);
  await event(launch);await btn(id).click();await check('Check Dolphin');
  await event({...launch,opening:false,detached:false,needsCheck:false});
  await menu.waitFor({state:'hidden'});
  assert.equal((await btn(id).locator('.badge').innerText()).trim(),'Running');
  await event({...launch,key:'older'},true);
  assert.equal((await btn(id).locator('.badge').innerText()).trim(),'Running');
  await event({...launch,opening:false,detached:false,needsCheck:false},true);
  assert.equal(await btn(id).locator('.badge').count(),0);
  console.log('PASS Dolphin prompt, cancel, zero activity, real game and stale exit');
  assert.equal(await page.locator('section[aria-label="Quick launch"] .section button').count(),0);
  assert.equal(await page.locator('.track > .quick-more:last-child').count(),1);
  const board=page.locator('.launch-board');
  const shelf=page.locator('.launch-band'), grid=page.locator('.catalog');
  const openBoard=async()=>{
    const before=await order();
    await end.click();await board.waitFor();
    assert.equal(await popup.count(),0);assert.equal(await end.count(),0);
    assert.deepEqual(await order(),before);
    assert.equal(await page.locator('header h1').innerText(),'Your Apps & Games');
    assert.equal(await grid.locator('[data-a=media-addHome]').count(),1);
    assert.equal(await grid.locator('[data-a=addLauncher]').count(),1);
    const lower=await grid.locator('.tile').evaluateAll(els=>els.map(e=>e.dataset.v));
    assert.ok(before.every(id=>!lower.includes(id)));
  };
  const leave=async()=>{
    await pad('b');await end.waitFor();assert.equal(await active(),'quickMore');
  };
  await openBoard();
  await pad('down');assert.equal(await active(),'media-addHome');
  await pad('a');await check('Add to Quick launch');await back();
  await pad('right');await pad('a');
  assert.equal(await page.evaluate(()=>testCalls.filter(c=>c.op==='addLauncher').length),1);
  await leave();await press('down');await press('up');await board.waitFor();
  await page.locator('header button[data-a=back]').click();await end.waitFor();
  console.log('PASS end tile opens page, synced row, add actions and Back');
  const original=await order();
  await btn('tool').focus();await press('down');await shown();await press('up');await shown();
  assert.equal(await active(),'quickMove');
  await pad('a');await pad('right');
  assert.deepEqual(await order(),['media-demo','auto','tool',id]);
  assert.deepEqual(await page.evaluate(()=>P.dock),['media-demo','tool']);
  await pad('b');
  assert.deepEqual(await order(),original);
  assert.equal(await page.evaluate(()=>document.activeElement.dataset.v),'tool');
  await right('tool');await opt('quickMove').click();
  await opt('quickShift').last().click();await opt('quickPlace').click();
  assert.deepEqual(await page.evaluate(()=>P.dock),['media-demo','auto','tool',id]);
  await page.evaluate(()=>render());assert.deepEqual(await order(),['media-demo','auto','tool',id]);
  await right('tool');await pad('a');await pad('left');await pad('a');
  assert.deepEqual(await order(),original);
  assert.deepEqual(await page.evaluate(()=>P.dock),original);
  await page.evaluate(()=>{P.dock=['media-demo','tool'];render()});
  console.log('PASS preview, Back cancels, Place saves, utility tile excluded');
  await openBoard();
  await right('tool');await shown();await opt('quickMove').click();await pad('right');await pad('b');
  assert.deepEqual(await order(),original);
  await right('tool');await shown();await opt('quickRemove').click();
  assert.equal(await grid.locator('[data-v=tool]').count(),1);
  await leave();
  assert.equal(await btn('tool').count(),0);
  await right('auto');await shown();await pad('down');await pad('a');
  assert.equal(await btn('auto').count(),0);
  const stored=await page.evaluate(()=>testCalls.filter(m=>m.op==='save').at(-1).v);
  assert.deepEqual(stored.quickHidden,['tool','auto']);
  await page.evaluate(()=>go('Library','All'));
  await right('tool');await check('App options');
  assert.equal(await page.locator('[data-a=pin]').first().innerText(),'Pin to Quick launch');
  await page.locator('[data-a=pin]').first().click();await back();
  await page.evaluate(()=>go('Home'));await btn('tool').waitFor();
  console.log('PASS unpin and restore, automatic suggestions stay off the row');
  await btn('tool').focus();await press('down');await press('cancel');await press('up');
  await page.waitForTimeout(590);assert.equal(await menu.count(),0);assert.equal(await launchCount(),0);
  await btn('media-demo').focus();await press('down');await shown();await press('up');await openFull('Demo Service');
  await btn('media-demo').focus();await pad('y');await check('Demo Service');await back();
  await btn('tool').click({delay:730});await openFull('App options');
  await btn(id).click({delay:700});await openFull('Title details');
  await btn('tool').focus();await page.keyboard.down('Enter');await shown();await page.keyboard.up('Enter');await openFull('App options');
  await btn('tool').focus();await page.keyboard.down('Space');await shown();await page.keyboard.up('Space');await dismiss();
  console.log('PASS controller hold, release, cancel, Y, mouse and keyboard holds');
  for(const n of [1,2,3]){
   await page.evaluate(n=>{P.menu=menuStyles[n];classicGroup=1;render(true)},n);
   await right('tool');await openFull('App options');
   await right('media-demo');await openFull('Demo Service');
   await openBoard();await leave();
  }
  console.log('PASS three classic menus');
  await page.evaluate(()=>{P.menu=menuStyles[0];go('Media')});
  const card=page.locator('main .stream-tile').first();
  await card.click({button:'right'});await check('Demo Service');await back();
  const cdp=await c.newCDPSession(page);
  const holdTouch=async loc=>{
   const r=await loc.boundingBox();
   await cdp.send('Input.dispatchTouchEvent',{type:'touchStart',touchPoints:[{x:r.x+r.width/2,y:r.y+r.height/2}]});
   await page.waitForTimeout(700);
   await cdp.send('Input.dispatchTouchEvent',{type:'touchEnd',touchPoints:[]});
   await page.waitForTimeout(100);
  };
  await holdTouch(card);await check('Demo Service');await back();
  await page.evaluate(()=>go('Home'));
  await holdTouch(btn('media-demo'));await shown();
  await opt('quickRemove').tap();
  assert.deepEqual(await order(),['tool',id]);
  assert.equal(await page.evaluate(()=>P.services.length),1);
  await openBoard();
  await holdTouch(btn('media-demo'));await shown(true);await opt('quickAddItem').tap();
  assert.equal(await shelf.locator('[data-v=media-demo]').count(),1);
  await right('media-demo');await shown();await opt('quickRemove').click();
  await grid.locator('[data-a=media-addHome]').click();await page.locator('[data-a=media-pin]').first().click();
  await shelf.locator('[data-v=media-demo]').waitFor();await leave();
  await btn('media-demo').waitFor();
  console.log('PASS Media grid, touch hold, remove and restore a service');
  await page.evaluate(()=>{
   window.oldLaunch=[P.dock,P.quickHidden,lib];
   P.dock=[];P.quickHidden=[];setLib({...lib,games:[]});render(true)
  });
  await openBoard();await leave();
  await openBoard();assert.equal(await page.locator('.strip-empty').count(),1);
  await pad('x');assert.deepEqual(await order(),['media-demo']);
  await right('media-demo');await opt('quickRemove').click();await leave();
  await page.evaluate(()=>{setLib({...lib,games:oldLaunch[2].games.slice(0,1)});render(true)});
  await right(id);await shown();assert.ok(await opt('quickMove').isDisabled());assert.equal(await active(),'quickOptions');
  await opt('quickRemove').click();assert.equal(await active(),'quickMore');assert.deepEqual(await order(),[]);
  await page.evaluate(()=>{
   const g=oldLaunch[2].games[0];
   P.dock=['offline-ref'];P.quickHidden=[];
   setLib({...lib,games:Array.from({length:80},(_,n)=>({...g,id:'game'+n,name:'Title '+n}))});
   go('Home')
  });
  await btn('game0').focus();await page.keyboard.press('End');assert.equal(await active(),'quickMore');
  await openBoard();await leave();
  await openBoard();
  await btn('game0').focus();await page.keyboard.press('End');
  assert.equal(await page.evaluate(()=>document.activeElement.dataset.v),'game11');
  await pad('down');await page.keyboard.press('End');
  assert.equal(await page.evaluate(()=>document.activeElement.dataset.v),'game79');
  assert.ok(await grid.evaluate(e=>e.scrollTop>0));
  assert.ok((await shelf.boundingBox()).y>=0);
  await press('down');await shown(true);await press('up');await pad('a');
  assert.ok((await order()).includes('game79'));
  await right('game79');await shown();await opt('quickRemove').click();
  await right('game11');await shown();await opt('quickMove').click();
  await pad('right');assert.equal((await order()).at(-1),'game11');
  for(let n=0;n<11;n++)await pad('left');
  await pad('a');assert.equal((await order())[0],'game11');
  await leave();assert.equal((await order())[0],'game11');
  assert.equal(await page.evaluate(()=>P.dock.at(-1)),'offline-ref');
  assert.ok(await page.evaluate(()=>!P.dock.includes(quickLaunch.endId)));
  await page.evaluate(()=>{[P.dock,P.quickHidden]=oldLaunch;setLib(oldLaunch[2]);go('Home')});
  console.log('PASS empty row, single item, scrolling, boundaries and hidden pin retention');



  await openBoard();
  await page.evaluate(()=>window.withLauncher=true);await grid.locator('[data-a=addLauncher]').click();
  await shelf.locator('[data-v=extra-app]').waitFor();await leave();
  assert.ok((await order()).includes('extra-app'));
  await btn('tool').focus();await press('down');assert.equal(await launchCount(),0);
  await press('up');await page.waitForTimeout(120);
  assert.equal(await launchCount(),1);
  assert.deepEqual(errors,[]);
  console.log('PASS quick tap launches only once');
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
