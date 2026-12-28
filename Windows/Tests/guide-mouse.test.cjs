// Real Guide HTML and CSS, an in-memory WebView bridge and no desktop input.
const {chromium}=require('playwright'),assert=require('node:assert/strict');
const path=require('node:path'),fs=require('node:fs');
const ui=path.resolve(__dirname,'../ui');
(async()=>{
 const browser=await chromium.launch({headless:true,executablePath:process.env.EDGE_EXE||
  path.join(process.env['ProgramFiles(x86)'],'Microsoft/Edge/Application/msedge.exe')});
 try{
  const page=await browser.newPage({viewport:{width:422,height:744}});
  const errors=[];
  page.on('pageerror',e=>errors.push(e.message));
  await page.route('**/*',r=>{
   const u=new URL(r.request().url()),file=path.join(ui,path.basename(u.pathname));
   return u.origin==='https://guide.test.invalid'&&fs.existsSync(file)?r.fulfill({path:file}):r.abort();
  });
  await page.addInitScript(()=>{
   window.calls=[];
   window.testState={active:true,target:'Hub',family:'xbox',power:'89%',display:'TV',picture:'none',
    size:1,corner:0,mediaName:'Video',mouseControl:false,padRoute:'Popup',audio:{game:{},media:{},discord:{}}};
   let deliver;
   window.chrome.webview={
    addEventListener:(_,fn)=>{deliver=fn},
    postMessage(msg){
     if(msg.op!=='init')calls.push(msg);
     let response=msg.op==='init'?testState:null;
     if(!window.fail&&msg.action==='overlayPriority')response={...testState,overlayPriority:msg.key==='on'};
     if(!window.fail&&msg.action==='controllerNavigation')response={...testState,controllerNavigation:msg.key};
     if(response)Object.assign(testState,response);
     deliver({data:{id:msg.id,error:window.fail?'Window closed':null,response}});
    }
   };
  });
  await page.goto('https://guide.test.invalid/guide.html');
  await page.waitForFunction(()=>document.querySelector('#dismiss use')?.getBBox().width>0);
  const focus=async action=>{
   const result=await page.evaluate(()=>{
    const el=document.activeElement,r=el.getBoundingClientRect();
    const visible=r.top>=0&&r.bottom<=innerHeight&&r.left>=0&&r.right<=innerWidth;
    return [el.dataset.action,getComputedStyle(el).outlineStyle,visible,el.scrollWidth<=el.clientWidth+1];
   });
   assert.deepEqual(result,[action,'solid',true,true]);
  };
  const key=key=>page.evaluate(key=>receive({key}),key);
  const draw=(state,opened=true)=>page.evaluate(({state,opened})=>{
   Object.assign(testState,state);receive({opened,state:{...testState}});
  },{state,opened});
  const latest=()=>page.evaluate(()=>calls.map(c=>[c.action,c.key]).at(-1));
  await focus('controls:mouse');
  assert.equal(await page.getByRole('button',{name:'App control'}).getAttribute('aria-pressed'),'true');
  assert.match(await page.locator('.inputModes p').innerText(),/Pop-up/);
  if(process.env.GUIDE_SCREENSHOT)await page.screenshot({path:process.env.GUIDE_SCREENSHOT});
  await key('left');await focus('controls:app');await key('right');await focus('controls:mouse');
  await key('a');assert.deepEqual(await latest(),['controls','mouse']);
  await draw({mouseControl:true,padRoute:'Mouse',family:'ps'});
  await focus('controls:app');
  assert.match(await page.locator('.inputModes p').innerText(),/× clicks/);
  await page.keyboard.press('Enter');assert.deepEqual(await latest(),['controls','app']);
  console.log('PASS D-pad, Select, keyboard return and controller labels');
  await draw({mouseControl:false,padRoute:'Mouse',family:'xbox'});
  assert.equal(await page.getByRole('button',{name:'App control'}).getAttribute('aria-pressed'),'true');
  assert.equal(await page.getByRole('button',{name:'Mouse control'}).getAttribute('aria-pressed'),'false');
  assert.match(await page.locator('.inputModes p').innerText(),/left stick first.*A.*pop-up/);
  await key('b');assert.deepEqual(await latest(),['dismiss','']);
  console.log('PASS automatic pop-up instructions preserve App control and Back');
  await draw({active:false,mouseControl:false,padRoute:'Desktop'});
  await focus('home');await page.keyboard.press('ArrowUp');
  await page.keyboard.press('ArrowRight');await focus('controls:mouse');
  await draw({power:'17%'},false);await focus('controls:mouse');
  await page.evaluate(()=>window.fail=true);
  await page.keyboard.press('Enter');await focus('controls:mouse');
  assert.equal(await page.locator('#toast').textContent(),'Window closed');
  await page.evaluate(()=>window.fail=false);
  await key('b');assert.deepEqual(await latest(),['dismiss','']);
  console.log('PASS pre-login keyboard access, focus on refresh and failed switch, Back');
  await page.setViewportSize({width:340,height:500});
  await draw({active:true,game:'g',gameName:'Sample',video:'v',videoName:'Plex',mediaName:'Plex',
   control:'game',picture:'video',padRoute:'Game',family:'xbox'});
  await focus('game');await key('up');await focus('controls:app');
  await key('right');await focus('controls:mouse');await key('down');await focus('video');
  await page.keyboard.press('Escape');assert.deepEqual(await latest(),['dismiss','']);
  assert.deepEqual(errors,[]);
  console.log('PASS small screen, protected game, media selection and Escape');
  await draw({active:true,game:null,mouseControl:false,padRoute:'Desktop',overlayPriority:false,controllerNavigation:'default'});
  const button=a=>page.locator('[data-action="'+a+'"]');
  const go=async a=>button(a).click();
  await go('more');
  await button('pauseOptions').focus();await key('down');await focus('priorityOptions');
  await key('a');await focus('back');
  await key('down');await key('right');await focus('overlayPriority:on');
  await key('a');await focus('overlayPriority:on');
  assert.deepEqual(await latest(),['overlayPriority','on']);
  assert.equal(await button('overlayPriority:on').getAttribute('aria-pressed'),'true');
  assert.equal(await button('askNavigation:default').getAttribute('aria-pressed'),'true');
  await key('down');await key('left');await key('left');await focus('askNavigation:off');
  const count=await page.evaluate(()=>calls.length);
  await key('a');await focus('back');
  assert.match(await page.locator('main').innerText(),/everyone on this PC/);
  await key('b');await focus('askNavigation:off');
  assert.equal(await page.evaluate(()=>calls.length),count);
  await key('a');await key('down');await focus('back');
  await key('down');await focus('applyNavigation');
  await draw({power:'84%'},false);await focus('applyNavigation');
  await key('a');await focus('askNavigation:off');
  assert.deepEqual(await page.evaluate(()=>{let c=calls.at(-1);return [c.action,c.key,c.confirmed,c.previous]}),
   ['controllerNavigation','off',true,'default']);
  assert.equal(await button('askNavigation:off').getAttribute('aria-pressed'),'true');
  await key('a');assert.equal(await page.evaluate(()=>calls.length),count+1);
  await key('b');await focus('priorityOptions');await key('b');await focus('more');
  console.log('PASS priority, independent Windows confirmation, Cancel, no duplicate request and return focus');
  await draw({active:false});await go('priorityOptions');await go('askNavigation:default');
  await draw({controllerNavigation:'on'},false);
  assert.equal(await button('applyNavigation').count(),0);
  await page.keyboard.press('Escape');await focus('askNavigation:default');
  await page.keyboard.press('Enter');await page.evaluate(()=>window.fail=true);
  await go('applyNavigation');await focus('back');
  assert.equal(await page.locator('#toast').textContent(),'Window closed');
  await page.evaluate(()=>window.fail=false);
  await page.keyboard.press('Escape');await focus('askNavigation:default');
  await page.keyboard.press('Enter');await go('applyNavigation');
  assert.equal(await button('askNavigation:default').getAttribute('aria-pressed'),'true');
  await page.keyboard.press('Escape');await focus('priorityOptions');
  await draw({controllerNavigation:'unknown'});await go('priorityOptions');
  assert.equal(await page.locator('[data-action^="askNavigation:"]').count(),0);
  console.log('PASS pre-login priority, stale state, approval refusal, default restoration and unsupported Windows setting');
  assert.deepEqual(errors,[]);
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
