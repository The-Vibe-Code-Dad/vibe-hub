// Render the real Guide with local fixtures, without contacting a player or a game.
const path=require('node:path'),fs=require('node:fs'),assert=require('node:assert/strict');
const {chromium}=require('playwright');
const {installBridge,guideState,library,owner}=require('./bridge.cjs');
const ui=path.resolve(process.env.VIBE_TEST_INSTALLED||path.join(__dirname,'..'),'ui');
(async()=>{
 const browser=await chromium.launch({executablePath:path.join(process.env['ProgramFiles(x86)'],'Microsoft/Edge/Application/msedge.exe'),headless:true,args:['--disable-background-networking','--disable-gpu']});
 try{
  const page=await browser.newPage({viewport:{width:422,height:744},deviceScaleFactor:2});
  const errors=[];page.on('pageerror',e=>errors.push(e.message));page.setDefaultTimeout(3000);
  await page.route('**/*',r=>{
   const u=new URL(r.request().url()),file=path.join(ui,u.pathname);
   if(u.origin!=='https://guide.test.invalid'||!file.startsWith(ui+path.sep)||!fs.existsSync(file))return r.abort();
   return r.fulfill({path:file})
  });
  const video={...guideState(),game:'',gameName:'',videoName:'YouTube',mediaName:'YouTube',target:'YouTube',power:'77%'};
  video.audio.game={available:false,level:null};
  await page.addInitScript(installBridge,{init:video});
  await page.goto('https://guide.test.invalid/guide.html');
  const button=action=>page.locator('button[data-action="'+action+'"]');
  const pad=key=>page.evaluate(key=>window.fakePad(key),key);
  const focused=()=>page.evaluate(()=>document.activeElement.dataset.action);
  const min=button('minimizeHub');await min.waitFor();
  for(const [name,state] of Object.entries({media:video,home:{...video,video:''},picker:{...video,active:false,video:''},game:{...guideState(),picture:'video'},launcher:{...guideState(),launcher:'test',video:''}})){
   for(const [width,height] of [[422,744],[422,600],[366,540],[320,490]]){
    await page.setViewportSize({width,height});
    await page.evaluate(state=>window.receive({state,opened:true}),state);
    assert.equal(await min.count(),1);
    const paired=name==='media'||name==='home';
    if(paired){
     await button('more').focus();await pad('down');
     assert.equal(await focused(),'minimizeHub');await pad('left');assert.equal(await focused(),'home');
     await pad('right');assert.equal(await focused(),'minimizeHub');
    }else{
     await min.evaluate(el=>{el.focus({preventScroll:true});el.scrollIntoView({block:'nearest'})});
    }
    const layout=await min.evaluate(el=>{
     const rect=el.getBoundingClientRect(),viewport=el.closest('main').getBoundingClientRect();
     const peer=document.querySelector('button[data-action="home"]').getBoundingClientRect();
     const label=el.querySelector('span'),style=getComputedStyle(el),ring=parseFloat(style.outlineWidth)+parseFloat(style.outlineOffset);
     const before=el.parentElement.previousElementSibling.getBoundingClientRect();
     return {h:rect.height,w:rect.width,peerH:peer.height,peerW:peer.width,gap:rect.top-before.bottom,ring,
      space:Math.min(rect.top-viewport.top,viewport.bottom-rect.bottom,rect.left-viewport.left,viewport.right-rect.right),
      fits:!!label&&label.scrollWidth<=label.clientWidth&&!el.querySelector('small')};
    });
    const msg=JSON.stringify({name,width,height,...layout});
    assert(layout.fits&&layout.h<=38&&layout.ring===4&&layout.space>=layout.ring-.5&&layout.gap>=7,msg);
    if(paired)assert(layout.h===layout.peerH&&Math.abs(layout.w-layout.peerW)<1,msg);
    if(name==='media'){
     if(width===422&&height===744&&process.env.VIBE_CAPTURE){
      await page.screenshot({path:path.join(process.env.VIBE_CAPTURE,'Guide.png')});
      const bounds=await button('games').boundingBox(),y=Math.floor(bounds.y-9);
      await page.screenshot({path:path.join(process.env.VIBE_CAPTURE,'Guide-controls.png'),clip:{x:0,y,width,height:height-y}})
     }
     await pad('down');assert.equal(await focused(),'askVideo');await pad('up');
     assert(['home','minimizeHub'].includes(await focused()));
    }
   }
   console.log('PASS',name,'button size, label, spacing and focus at 4 viewport sizes')
  }
  assert.deepEqual(errors,[]);
  assert.deepEqual(await page.evaluate(()=>testCalls.filter(m=>m.op==='guideAction')),[]);
  // Start with default Guide focus. Use the D-pad only, including on a short screen.
  for(const family of ['xbox','ps','switch']){
   await page.evaluate(state=>window.receive({state,opened:true}),{...video,family});
   for(let i=0;i<24&&!['minimizeHub','home'].includes(await focused());i++){
    assert.notEqual(await focused(),'askVideo','Close must follow the window controls');
    await pad('down');
   }
   if(await focused()==='home')await pad('right');
   assert.equal(await focused(),'minimizeHub');
   await pad('down');assert.equal(await focused(),'askVideo');
   await pad('a');assert.equal(await focused(),'back');
   await pad('b');assert.equal(await focused(),'askVideo');
   await pad('up');if(await focused()==='home')await pad('right');
   assert.equal(await focused(),'minimizeHub');
   await pad('a');
  }
  assert.deepEqual(await page.evaluate(()=>testCalls.filter(m=>m.op==='guideAction').map(m=>m.action)),
   ['minimizeHub','minimizeHub','minimizeHub']);
  assert.deepEqual(errors,[]);
  const game={...guideState(),video:'',outputs:{devices:[],game:{},media:{},discord:{}}};
  await page.setViewportSize({width:320,height:490});
  await page.evaluate(state=>receive({state,opened:true}),game);
  const choices=button('services');
  assert.equal(await choices.count(),3);
  for(let index=0;index<3;index++){
   await choices.nth(index).focus();
   await pad('a');
   await button('pickVideo').waitFor();
   await pad('b');
   assert.equal(await choices.nth(index).evaluate(b=>b===document.activeElement),true);
  }
  await button('more').click();
  await button('outputs').click();
  await pad('b');
  assert.equal(await page.evaluate(()=>page),'more');
  assert.equal(await focused(),'outputs');
  await pad('b');
  assert.equal(await focused(),'more');

  await page.evaluate(()=>window.deferOp='guideAction');
  await choices.last().click();
  await page.evaluate(state=>{receive({state:{...state,power:'32%'}});replyLater([])},game);
  await button('pickVideo').waitFor();
  assert.equal(await page.locator('#padPower').textContent(),'32%');
  await pad('b');
  await choices.last().click();
  await page.evaluate(state=>{receive({state,opened:true});replyLater([])},video);
  assert.equal(await page.evaluate(()=>page),'main');
  assert.equal(await page.locator('#padPower').textContent(),'77%');
  console.log('PASS exact Guide return, nested Back, pending refresh and reopened session');
  assert.deepEqual(errors,[]);
  console.log('PASS D-pad from initial focus, cancel Close, confirm Minimize on Xbox, PlayStation and Switch layouts')
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
