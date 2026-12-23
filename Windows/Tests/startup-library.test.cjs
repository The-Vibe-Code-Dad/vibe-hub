// Test the Hub script against a local bridge. No external calls, installed
// players or game files are used. Glyphs are irrelevant to the timing test.
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');
const {chromium}=require('playwright');
const {owner,library,installBridge}=require('./bridge.cjs');
const origin='https://startup.test.invalid',ui=path.resolve(process.argv[2]||path.resolve(__dirname,'..'),'ui');
const pass=(ok,name)=>{assert.ok(ok,name);console.log('PASS '+name)};
(async()=>{
 const browser=await chromium.launch({headless:true,executablePath:path.join(process.env['ProgramFiles(x86)'],'Microsoft/Edge/Application/msedge.exe'),args:['--disable-background-networking','--disable-gpu']});
 try{
  const context=await browser.newContext({viewport:{width:1280,height:800},serviceWorkers:'block',acceptDownloads:false});
  await context.route('**/*',route=>{
   const url=new URL(route.request().url()),file=path.join(ui,url.pathname);
   if(url.origin!==origin||!file.startsWith(ui+path.sep))return route.abort();
   return fs.existsSync(file)?route.fulfill({path:file}):route.abort();
  });
  const page=await context.newPage(),errors=[];
  page.on('pageerror',e=>{console.error(e);errors.push(e.message)});
  page.setDefaultTimeout(6000);
  const saved=library('ready'),player={id:owner,name:'Test',face:0,dock:[]};
  saved.cfg.manual=[];saved.refreshing=true;saved.suggestions={};saved.checks={};
  const fresh=library('ready');fresh.cfg.manual=[];
  fresh.games.push({...fresh.games[0],name:'New game',id:'new-id',path:'Z:\\Fixture Games\\New.gb'});
  await page.addInitScript(installBridge,{init:{roster:[player],full:true,launchFull:true,version:'2.14.16'},entry:{players:{current:owner,players:[player]},running:[],library:saved},checkpoint:{}});
  async function open(){
   await page.goto(origin+'/hub.html');
   await page.locator('.player-card[data-a=switch]').first().click();
   await page.waitForSelector('.landing');
  }
  const send=async (data={startupLibrary:fresh,owner})=>page.evaluate(d=>window.receive(d),data);
  await open();
  pass(await page.evaluate(()=>P&&lib.refreshing&&G.length===1&&document.querySelector('.landing')&&!document.querySelector('.waiting')),'Home opens from the saved list before any scan result');
  pass(await page.evaluate(()=>!extraTools.needsSetup(G[0])),'Configured games stay launchable during the scan');
  await send({startupLibrary:fresh,owner:'not-this-player'});
  pass(await page.evaluate(()=>lib.refreshing&&G.length===1),'A refresh for another player is ignored');
  await page.evaluate(()=>window.fakePad('rb'));
  await page.locator('.grid .tile').first().focus();
  const tile=await page.evaluate(()=>document.activeElement.dataset.v);
  await send();
  pass(await page.evaluate(id=>tab==='Library'&&!modal&&G.length===2&&!!byID['new-id']&&document.querySelectorAll('.grid .tile').length===2&&document.activeElement.dataset.v===id,tile),'New title appears without moving focus from the existing tile');
  await send({startupLibrary:saved,owner});
  pass(await page.evaluate(()=>G.length===2&&!lib.refreshing),'Late duplicate does not replace a finished scan');
  await page.evaluate(()=>window.fakePad('b'));
  pass(await page.evaluate(()=>tab==='Home'&&!modal),'Controller Back returns to Home');
  await open();await page.evaluate(()=>{go('Library');search()});
  await page.locator('#search').fill('keep this');
  await send();
  pass(await page.evaluate(()=>modal==='search'&&document.activeElement.id==='search'&&$('#search').value==='keep this'&&G.length===2),'Typing in a search dialog survives the refresh');
  await page.keyboard.press('Escape');
  pass(await page.evaluate(()=>!modal&&document.querySelectorAll('.grid .tile').length===2),'Keyboard Back reveals the refreshed library');
  await open();await page.evaluate(()=>config('Game Boy'));
  await page.locator('#args').fill('preserve me');
  await page.evaluate(()=>$('#args').setSelectionRange(1,4));
  await send();
  pass(await page.evaluate(()=>modal==='config'&&document.activeElement.id==='args'&&$('#args').value==='preserve me'&&$('#args').selectionStart===1&&$('#args').selectionEnd===4&&dialog.innerText.includes('Gambatte')),'Emulator options update without losing edited arguments, selection or focus');
  await open();await page.evaluate(()=>{lib.cfg.players={};extraTools.launch(G[0])});
  await page.waitForSelector('.launch-setup');
  await send();
  pass(await page.evaluate(()=>modal==='launchSetup'&&dialog.innerText.includes('Gambatte')&&!testCalls.some(m=>m.op==='play')),'An open setup prompt gets new emulator options without launching anything');
  await open();await page.evaluate(()=>{window.cachedTile=$('.landing');window.fakePad('menu')});
  await send({startupLibrary:{...fresh,games:saved.games},owner});
  pass(await page.evaluate(()=>modal==='quick'&&window.cachedTile.isConnected&&!lib.refreshing),'No redraw or menu dismissal when titles match');
  await open();await send({startupFailed:true,owner});
  pass(await page.evaluate(()=>G.length===1&&!lib.refreshing&&$('#toast').innerText.includes('Rescan')&&!modal),'Failed refresh retains saved titles and offers recovery');
  pass(await page.evaluate(()=>!extraTools.needsSetup(G[0])),'Configured games remain launchable after a failed refresh');
  pass(!errors.length,'No uncaught interface errors');
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
