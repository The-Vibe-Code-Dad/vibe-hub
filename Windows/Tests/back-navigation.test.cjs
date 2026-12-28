// Run node Tests/back-navigation.test.cjs with Edge and Playwright. If available, test the Linux UI too.
// Set VIBE_TEST_INSTALLED to the installed Windows directory to verify a deployment.
// The WebView bridge is local to each test page. No real launch, save or media operations.
const path=require('node:path'),fs=require('node:fs'),assert=require('node:assert/strict');
const {chromium}=require('playwright');
const winSource=path.basename(__dirname)==='Tests'?path.resolve(__dirname,'..'):path.resolve(__dirname,'src/Windows');
const linuxSource=path.resolve(winSource,'../Linux');
const {installBridge,guideState,library,owner}=require('./bridge.cjs');
(async()=>{
 const browser=await chromium.launch({executablePath:path.join(process.env['ProgramFiles(x86)'],'Microsoft/Edge/Application/msedge.exe'),headless:true,args:['--disable-background-networking','--disable-gpu']});
 try{
 for(const os of (fs.existsSync(path.join(linuxSource,'ui/hub.html'))?['Windows','Linux']:['Windows'])){
  const context=await browser.newContext({viewport:{width:1280,height:800},serviceWorkers:'block',acceptDownloads:false});
  const ui=path.resolve(os==='Windows'?(process.env.VIBE_TEST_INSTALLED||winSource):linuxSource,'ui'),origin='https://back.test.invalid';
  console.log('Checking',os,fs.readFileSync(path.resolve(ui,'../VERSION'),'utf8').trim(),os==='Windows'&&process.env.VIBE_TEST_INSTALLED?'installed':'source');
  await context.route('**/*',route=>{
   const u=new URL(route.request().url()),filename=path.join(ui,u.pathname);
   if(u.origin!==origin||!filename.startsWith(ui+path.sep)||!fs.existsSync(filename))return route.abort();
   return route.fulfill({path:filename})
  });
  const page=await context.newPage(),errors=[];
  page.on('pageerror',e=>{console.error(e);errors.push(e.message)});
  page.setDefaultTimeout(3600);
  const player={id:owner,name:'Player',face:0,dock:[]},lib=library('ready');lib.cfg.manual=[];
  await page.addInitScript(installBridge,{init:{roster:[player],version:fs.readFileSync(path.resolve(ui,'../VERSION'),'utf8').trim(),launchFull:true,full:true,nativeStates:true},entry:{players:{current:owner,players:[player]},running:[],library:lib},checkpoint:{}});
  if(os==='Linux')await page.addInitScript(()=>window.webkit={});
  await page.goto(origin+'/hub.html');await page.waitForSelector('.player-card');
  const pad=key=>page.evaluate(key=>{
   if(key==='a'){window.receive({tilePress:'down'});window.receive({tilePress:'up'})}
   else window.fakePad(key);
  },key);
  const activeTab=()=>page.evaluate(()=>tab);
  const blur=()=>page.evaluate(()=>document.activeElement?.blur());
  const keyPress=(key,repeat=false)=>page.evaluate(({key,repeat})=>document.dispatchEvent(new KeyboardEvent('keydown',{key,repeat,bubbles:true,cancelable:true})),{key,repeat});
  const mouseBack=()=>page.evaluate(()=>['mousedown','mouseup','auxclick'].map(type=>document.body.dispatchEvent(new MouseEvent(type,{button:3,cancelable:true,bubbles:true}))));
  const allBack=async()=>{await blur();await back();await keyPress('BrowserBack');await keyPress('GoBack');await mouseBack();await page.keyboard.press('Alt+ArrowLeft')};
  const windowCalls=()=>page.evaluate(()=>testCalls.filter(m=>['stop','close','min','leaveProfile','parkProfile','mediaCommand','play','companion'].includes(m.op)).map(x=>x.op));
  const count=()=>page.evaluate(()=>testCalls.filter(m=>m.op==='min').length);
  const action=()=>page.evaluate(()=>document.activeElement?.dataset.a);
  const view=()=>page.evaluate(()=>modal);
  const back=async()=>{await pad('b');await pad('b');await page.keyboard.press('Escape')};
  await allBack();assert.equal(await count(),0);
  assert.doesNotMatch(await page.locator('footer').innerText(),/Minimize/);
  await pad('y');await page.locator('.player-card[data-a=rename]').first().waitFor();await pad('b');
  await page.locator('.player-card[data-a=switch]').first().waitFor();assert.equal(await count(),0);
  await pad('menu');assert.equal(await view(),'pickerQuick');assert.equal(await action(),'full');
  await pad('b');assert.equal(await view(),'');assert.equal(await count(),0);
  await pad('menu');await pad('right');assert.equal(await action(),'min');
  await pad('a');assert.equal(await count(),1);assert.equal(await view(),'');
  await page.locator('.player-card[data-a=switch]').first().click();await page.waitForSelector('.landing');
  await allBack();assert.equal(await count(),1);
  assert.match(await page.locator('footer').innerText(),/Quick panel/);
  await pad('rb');assert.equal(await page.evaluate(()=>tab),'Library');await back();
  assert.equal(await page.evaluate(()=>tab),'Home');assert.equal(await count(),1);
  await pad('menu');assert.equal(await view(),'quick');
  if (process.env.VIBE_CAPTURE) await page.locator('.dialog').screenshot({path:path.join(process.env.VIBE_CAPTURE,'quick-'+os+'.png')});
  await pad('right');assert.equal(await action(),'min');await pad('b');assert.equal(await view(),'');
  assert.equal(await count(),1);
  await pad('menu');await pad('right');await pad('a');assert.equal(await count(),2);assert.equal(await view(),'');
  for(const family of ['xbox','ps','switch']){
   await page.evaluate(family=>padGuide.set(family),family);await back();assert.equal(await count(),2);
   await pad('menu');await pad('b');assert.equal(await view(),'')
  }
  // A focused Minimize button must not be activated by Back.
  await page.locator('footer [data-a=min]').focus();await pad('b');assert.equal(await count(),2);
  await page.locator('footer [data-a=min]').click();assert.equal(await count(),3);
  await page.evaluate(()=>go('Quick launch'));await pad('b');assert.equal(await activeTab(),'Home');
  await page.evaluate(()=>act('platform','Game Boy'));await pad('b');assert.equal(await activeTab(),'Home');
  await page.evaluate(()=>{go('Library');bulk=true;selected.add('fixture-01')});await pad('b');
  assert.equal(await page.evaluate(()=>bulk||selected.size>0),false);assert.equal(await activeTab(),'Library');
  await page.evaluate(()=>go('Library','All','','sample'));await pad('b');
  assert.equal(await page.evaluate(()=>query),'');assert.equal(await activeTab(),'Library');
  await pad('b');assert.equal(await activeTab(),'Home');
  await page.evaluate(()=>go('Media'));await pad('b');assert.equal(await activeTab(),'Home');
  await page.evaluate(()=>go('Activity'));await pad('b');assert.equal(await activeTab(),'Home');
  await page.evaluate(()=>go('Collections'));await pad('b');assert.equal(await activeTab(),'Home');
  await page.evaluate(()=>{go('Library');show('test','Dialog',btn('back','','x','Back'))});
  assert.deepEqual(await mouseBack(),[false,false,false]);assert.equal(await view(),'');assert.equal(await activeTab(),'Library');
  await keyPress('Escape',true);assert.equal(await activeTab(),'Library');
  await keyPress('GoBack');assert.equal(await activeTab(),'Home');
  await pad('view');assert.equal(await view(),'search');
  await page.locator('#search').fill('term');await page.keyboard.press('End');await page.keyboard.press('Backspace');
  assert.equal(await page.locator('#search').inputValue(),'ter');assert.equal(await view(),'search');
  await keyPress('BrowserBack');assert.equal(await view(),'');
  await page.evaluate(()=>{go('Library');show('saving','Saving','<progress></progress>')});
  await pad('b');assert.equal(await view(),'saving');await page.evaluate(()=>close());
  await page.evaluate(()=>show('mediaControls','Media',btn('media-command','resume','monitor-play','Return to player')));
  await pad('b');assert.equal(await view(),'');assert.equal(await activeTab(),'Library');
  await page.evaluate(()=>show('mediaControls','Media',btn('media-command','resume','monitor-play','Return to player')));
  await page.keyboard.press('Escape');assert.equal(await view(),'');
  await page.evaluate(()=>go('Home'));await allBack();
  assert.deepEqual(await windowCalls(),['min','min','min']);
  await page.evaluate(()=>settings('Library'));await pad('b');assert.equal(await view(),'');assert.equal(await count(),3);
  assert.equal(await page.evaluate(()=>testCalls.some(x=>['stop','close','leaveProfile','parkProfile','play'].includes(x.op))),false);
  console.log('PASS',os,'picker, Home (no focus and minimize focused), dialogs, all tabs, filters, bulk, search, save guard, media, mouse, Alt+Left, Escape, B and three explicit minimize routes');
  if(os==='Windows'){
   const work=await page.evaluate(()=>{
    // Count reads instead of imposing a time budget on a particular computer.
    let reads=0;
    const games=Array.from({length:640},(_,i)=>({
     id:'g'+i,kind:'rom',online:true,name:'Item '+i,path:'Test/'+i+'.rom',
     get platform(){reads++;return 'System '+(i%32)}
    }));
    setLib({...lib,games});
    P.hidden=['g0','g1'];P.fav=['g0','g1','g2'];P.folders=[{id:'folder',name:'Sample',ids:['g0','g2','g3']}];
    P.homeLayout={platforms:{order:['System 2'],hidden:['System 4']}};
    go('Home');
    const measure=fn=>{reads=0;fn();return reads/games.length};
    const normal=measure(()=>homeLayout.page());
    const cards=[...document.querySelectorAll('.platform')];
    const first=cards[0].dataset.v,hidden=cards.some(el=>el.dataset.v==='System 4');
    const count=cards.find(el=>el.dataset.v==='System 0').querySelector('small').innerText;
    P.menu=menuStyles[1];classicGroup=2;
    const classic=measure(()=>homeLayout.page());
    const folders=measure(collections),recommendations=measure(()=>suggestedSystems(true));
    const list=(name,group='')=>{filter=name;folder=group;return results().map(g=>g.id)};
    const before=[list('Hidden'),list('Favorites'),list('All','folder')];
    P.hidden.splice(0,1,'g2');P.fav.splice(1,1,'g3');
    const after=[list('Hidden'),list('Favorites'),list('All','folder')];
    P={...P,id:'next',hidden:[],fav:['g1']};
    return {normal,classic,folders,recommendations,first,hidden,count,before,after,other:list('Favorites')};
   });
   assert.deepEqual([work.first,work.hidden,work.count],['System 2',false,'19 games']);
   assert.deepEqual(work.before,[['g0','g1'],['g2'],['g2','g3']]);
   assert.deepEqual(work.after,[['g1','g2'],['g0','g3'],['g0','g3']]);
   assert.deepEqual(work.other,['g1']);
   for(const name of ['normal','classic','folders','recommendations'])
    assert.ok(work[name]<16,name+' read each game platform '+work[name]+' times on average');
   console.log('PASS Platform counts, Home order, hidden titles, collections and fresh per-player lookups');
   for(const active of [false,true]){
    const guide=await context.newPage();guide.setDefaultTimeout(3500);
    guide.on('pageerror',e=>{console.error(e);errors.push(e.message)});
    const state=guideState();state.active=active;
    if(!active){state.game='';state.video=''}
    await guide.addInitScript(installBridge,{init:state});
    await guide.goto(origin+'/guide.html');
    const target=guide.locator('button[data-action=minimizeHub]');await target.waitFor();
    if(active){
     await guide.locator('[data-action=more]').click();
     await guide.evaluate(()=>fakePad('b'));
     assert.equal(await guide.evaluate(()=>page),'main');
     assert.deepEqual(await guide.evaluate(()=>testCalls.filter(m=>m.op==='guideAction').map(m=>m.action)),[]);
    }
    await guide.evaluate(()=>fakePad('b'));
    assert.deepEqual(await guide.evaluate(()=>testCalls.filter(m=>m.op==='guideAction').map(m=>m.action)),['dismiss']);
    await guide.evaluate(()=>{const b=document.querySelector('[data-action=minimizeHub]');b.focus();fakePad('a')});
    assert.deepEqual(await guide.evaluate(()=>testCalls.filter(m=>m.op==='guideAction').map(m=>m.action)),['dismiss','minimizeHub']);
    console.log('PASS Guide Back and explicit minimize, active player =',active);
    await guide.close()
   }
  }
  assert.deepEqual(errors,[]);await context.close()
 }
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
