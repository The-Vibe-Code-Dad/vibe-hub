// Headless tests for keyboard and controller input on an isolated bridge.
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');
const {chromium}=require('playwright');
const {owner,library,installBridge}=require('./bridge.cjs');
const ui=path.resolve(process.argv[2]||path.resolve(__dirname,'..'),'ui'), origin='https://organiser.test.invalid';
const pass=(ok,label)=>{assert.ok(ok,label);console.log('PASS '+label)};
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
  page.on('pageerror',e=>errors.push(e.message));
  page.setDefaultTimeout(5000);
  const lib=library('ready'),player={id:owner,name:'Player',face:0,dock:[]};
  lib.cfg.manual=[];lib.cfg.sources=[{path:'D:\\',deep:true}];
  await page.addInitScript(installBridge,{init:{roster:[player],full:true,launchFull:true,version:'2.14.16'},entry:{players:{current:owner,players:[player]},running:[],library:lib},checkpoint:{}});
  await page.goto(origin+'/hub.html');
  await page.locator('.player-card[data-a=switch]').first().click();
  await page.waitForSelector('.landing');
  const pad=key=>page.evaluate(k=>window.fakePad(k),key), key=k=>page.keyboard.press(k);
  const focus=()=>page.evaluate(()=>document.activeElement?.dataset?.a);
  const button=name=>page.locator('[data-a=rom-'+name+']').first();
  const shot=async name=>{
   if(!process.env.ROM_SCREENSHOTS)return;
   await page.evaluate(async()=>{await document.fonts.ready;await Promise.all(document.getAnimations().filter(a=>a.effect.getTiming().iterations===1).map(a=>a.finished.catch(()=>{})))});
   await page.screenshot({path:path.join(process.env.ROM_SCREENSHOTS,name+'.png')});
  };
  await page.evaluate(()=>{
   settings('Library');
   window.preview={token:'local-preview',sorted:12,
    moves:[['gb','Cobalt Bay.gb'],['gbc','Orbital Run.gbc'],['gba','Copper Sky.gba'],['n64','Snow Circuit.z64'],['nds','Summer Camp.nds'],['nes','Wildwood.nes'],['snes','Lakeside.sfc']].map(([folder,file])=>({source:'D:\\Downloads\\'+file,target:'D:\\'+folder+'\\'+file})),
    skipped:[{file:'D:\\Downloads\\Disc.iso',reason:'Unclear system or part of a set'},{file:'D:\\Downloads\\Sun.gba',reason:'Destination already in use'}]};
  });
  await pad('down'); await pad('down');
  pass(await focus()==='rom-start','D-pad reaches ROM organiser from Library settings');
  await shot('settings');
  await pad('a');
  await button('preview').waitFor();
  pass(await focus()==='rom-preview' && await page.evaluate(()=>parseFloat(getComputedStyle(document.activeElement).outlineWidth)>0),'Select opens the organiser with visible preview focus');
  await shot('organiser');
  await key('Escape');
  pass(await focus()==='rom-start','Escape restores Settings focus');
  await key('Enter');
  await button('preview').waitFor();
  await button('source').click();
  pass(await button('source').innerText().then(t=>t.includes('D:\\')),'Cancel in folder picker preserves the selection');
  pass(await button('rename').getAttribute('aria-pressed')==='false','Names stay unchanged until requested');
  await button('rename').focus();await pad('a');
  pass(await focus()==='rom-rename'&&await button('covers').getAttribute('aria-pressed')==='true','Controller selects rename with cover filenames by default');
  await shot('naming');
  await pad('down');await pad('a');
  pass(await focus()==='rom-covers'&&await button('region').getAttribute('aria-pressed')==='true','Turning off exact cover names enables clean names with region retained');
  await pad('down');await pad('a');
  pass(await focus()==='rom-region'&&await button('region').getAttribute('aria-pressed')==='false','Controller toggles region labels');
  await button('deep').click();
  await page.evaluate(()=>{
   preview.moves[0]={source:'D:\\gb\\Cobalt_Bay_(USA)_[!].gb',target:'D:\\gb\\Cobalt Bay.gb'};
   preview.moves[1]={source:'D:\\Downloads\\Orbital_Run_(U).gbc',target:'D:\\gbc\\Orbital Run.gbc'};
   preview.moves[2]={source:'D:\\gba\\Copper Sky, The (USA) (En,Fr).gba',target:'D:\\gba\\The Copper Sky.gba'};
  });
  await button('preview').click();
  await button('toggle').waitFor();
  pass(await page.evaluate(()=>testCalls.some(x=>x.cmd==='preview'&&x.rename&&!x.keepRegion))&&await button('toggle').innerText().then(t=>t.includes('Rename to')&&t.includes('Cobalt Bay.gb')),'Rename review shows the actual destination and sends native naming options');
  pass(await page.evaluate(()=>testCalls.find(x=>x.cmd==='preview')?.deep===false),'Folder depth reaches the host');
  await shot('review');
  await key('ArrowDown');
  pass(await focus()==='rom-toggle','Keyboard reaches the file list');
  await key('Enter');
  pass(await button('toggle').getAttribute('aria-pressed')==='false' && await focus()==='rom-toggle','Select excludes a file and retains row focus');
  await button('page').click();
  pass((await button('toggle').innerText()).includes('Wildwood'),'Next page displays the rest of the preview');
  await button('skipped').click();
  pass(await page.locator('.rom-issue').count()===2 && await button('confirm').count()===0,'Skipped files show reasons with no move button');
  await button('ready').click();
  pass(await button('toggle').getAttribute('aria-pressed')==='false','Selection survives tab and page changes');
  await button('all').click();await button('all').click();
  pass(await button('confirm').count()===0,'Empty selection has no move action');
  await button('all').click(); await button('toggle').click();
  await button('confirm').click();
  pass(await page.locator('.rom-organiser').innerText().then(t=>t.includes('Saves stay in place')),'Confirmation mentions external save associations');
  pass(await focus()==='rom-return','Confirmation defaults to Cancel');
  await pad('b');
  pass(await focus()==='rom-confirm' && await page.evaluate(()=>!testCalls.some(x=>x.cmd==='apply')),'Controller Back cancels without applying');
  await pad('a');await pad('right');await pad('a');
  await button('done').waitFor();
  pass(await page.evaluate(()=>{const r=testCalls.filter(x=>x.cmd==='apply');return r.length===1&&r[0].indexes.join()==='1,2,3,4,5,6'&&r[0].token==='local-preview'&&!r[0].source}),'Only selected indices and preview token are submitted');
  pass(await page.locator('.rom-issue').innerText().then(t=>t.includes('changed')),'Partial failures are visible');
  await pad('a');
  pass(await focus()==='rom-start','Done restores organiser focus');
  await page.setViewportSize({width:800,height:550});
  await page.evaluate(()=>{window.preview.moves=[];window.preview.skipped=[]});
  await key('Enter');await button('preview').click();
  await button('edit').waitFor();
  pass(await button('confirm').count()===0 && await page.evaluate(()=>dialog.scrollWidth<=dialog.clientWidth),'Empty preview fits a small window and offers no move');
  pass(!errors.length,'No page errors');
 } finally { await browser.close() }
})().catch(e=>{console.error(e);process.exitCode=1});
