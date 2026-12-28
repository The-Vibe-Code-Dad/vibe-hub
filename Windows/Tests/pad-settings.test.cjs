// Exercise the shipped Pad page with delayed and rejected WebView messages.
// No startup registrations or controller settings are read or written.
const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
const {chromium}=require('playwright');
const ui=path.resolve(__dirname,'../ui');
(async()=>{
 const browser=await chromium.launch({headless:true,executablePath:process.env.EDGE_EXE||
  path.join(process.env['ProgramFiles(x86)'],'Microsoft/Edge/Application/msedge.exe')});
 try{
  const page=await browser.newPage({viewport:{width:960,height:720}});
  page.setDefaultTimeout(5000);
  const errors=[];
  page.on('pageerror',e=>errors.push(e.message));
  await page.route('**/*',route=>{
   const u=new URL(route.request().url()),file=path.join(ui,path.basename(u.pathname));
   return u.origin==='https://pad.test.invalid'&&fs.existsSync(file)?route.fulfill({path:file}):route.abort()
  });
  await page.addInitScript(()=>{
   let receive;
   window.calls=[];window.fail=false;window.hold=false;
   window.chrome.webview={
    addEventListener:(_,fn)=>{receive=fn},
    postMessage(msg){
     const {op,id}=msg;
     if(op==='init')return receive({data:{id,response:{settings:{guard:true},startup:false,
      version:'test',guideKey:true,gameBar:'off',pauseGames:true}}});
     calls.push(msg);
     const error=window.fail?'Settings busy':null;
     window.fail=false;
     const response=op==='buttons'?{guideLogo:true,gameBar:'off'}:op==='pauseGamesState'?false:msg.enabled;
     const finish=()=>receive({data:{id,error,response}});
     if(window.hold){window.hold=false;window.release=finish}else finish()
    }
   };
  });
  await page.goto('https://pad.test.invalid/pad.html');
  for(const [route,heading] of [['Popup','Pop-up over full screen'],['Fullscreen','Full-screen window'],['Reserved','Game has control'],['Mouse','Mouse control']]){
   await page.evaluate(route=>receive({status:true,route,mouseControl:route==='Mouse',game:route!=='Mouse',
    connected:true,buttons:0,x:0,y:0,rx:0,ry:0,device:'Test controller'}),route);
   assert.equal(await page.innerText('#mode'),heading);
   assert.match(await page.innerText('#hint'),/Vibe Guide/);
  }
  console.log('PASS Pad identifies fullscreen, popup, game reservation and mouse control');
  await page.evaluate(()=>receive({status:true,route:'Mouse',mouseControl:false,game:false,
   connected:true,buttons:0,x:0,y:0,rx:0,ry:0,device:'Test controller'}));
  assert.equal(await page.innerText('#mode'),'Pop-up controls');
  assert.match(await page.innerText('#hint'),/left stick first.*App control stays on/);
  console.log('PASS temporary pointer instructions in App control');
  assert.deepEqual(await page.evaluate(()=>{
   receive({status:true,connected:true,paused:true,buttons:4096,x:0,y:0,rx:0,ry:0});
   document.querySelector('#keysGuide').click();
   return [document.querySelector('#mapping [data-k="4096"]').classList.contains('lit'),
    document.querySelector('#tryHint').textContent];
  }),[true,'Resume controls to use the keyboard.']);
  console.log('PASS Switching the button guide preserves held input and pause state without another report');
  await page.locator('#prefs').click();
  assert.deepEqual(await page.evaluate(async()=>{
   const d={status:true,connected:true,buttons:0,y:0,rx:0,ry:0};
   const change=async(value,fail=false)=>{
    const input=document.querySelector('#dead');
    window.fail=fail;input.value=value;await input.onchange();
   };
   const label=x=>{receive({...d,x});return document.querySelector('#live').textContent};
   await change(8);const low=label(.15);
   await change(45,true);const rejected=label(.15);
   await change(45);const high=document.querySelector('#live').textContent;
   label(.30);
   await change(21);
   return [low,rejected,high,document.querySelector('#live').textContent];
  }),['Stick moving','Stick moving','No input','Stick moving']);
  console.log('PASS Live input follows the saved dead zone after both accepted and rejected edits');

  const key=k=>page.keyboard.press(k);
  const checked=id=>page.locator('#'+id).getAttribute('aria-checked');
  const reject=()=>page.evaluate(()=>{window.fail=true});
  const focused=()=>page.evaluate(()=>[document.activeElement.id,getComputedStyle(document.activeElement).outlineStyle]);
  await page.locator('#guard').focus();await reject();await key('Space');
  assert.equal(await checked('guard'),'true');
  assert.equal(await page.locator('#toast').textContent(),'Settings busy');
  await key('Tab');await key('Space');
  assert.equal(await checked('fullscreen'),'false');
  assert.equal(await page.evaluate(()=>calls.at(-1).v.guard),true);
  console.log('PASS failed game mode stays unchanged on the next save');
  await reject();await page.selectOption('#family','ps');
  assert.equal(await page.inputValue('#family'),'auto');
  await reject();await page.selectOption('#guideCombo','off');
  assert.equal(await page.inputValue('#guideCombo'),'rb');
  await page.locator('#speed').focus();await reject();await key('ArrowRight');
  assert.equal(await page.inputValue('#speed'),'1150');
  assert.equal(await page.locator('#speed + b').innerText(),'1150');
  console.log('PASS rejected layout, fallback and slider edits restore the last saved value');
  await page.evaluate(()=>{window.hold=true});
  await page.locator('#startup').dblclick();
  assert.deepEqual(await page.evaluate(()=>calls.filter(m=>m.op==='startup').map(m=>m.v)),[true]);
  await page.evaluate(()=>release());
  assert.equal(await checked('startup'),'true');
  console.log('PASS repeated activation sends one startup request');
  await page.evaluate(()=>{window.hold=true;window.fail=true});
  await page.locator('#speed').focus();await key('ArrowRight');await key('ArrowRight');
  await page.evaluate(()=>release());
  assert.equal(await page.inputValue('#speed'),'1250');
  assert.equal(await page.evaluate(()=>calls.at(-1).v.speed),1250);
  console.log('PASS an older failure does not roll back a newer slider edit');
  await page.locator('#pauseGames').focus();await key('Space');
  assert.deepEqual(await focused(),['pauseGames','solid']);
  await page.locator('#reset').focus();await reject();await key('Enter');
  assert.equal(await checked('fullscreen'),'false');
  await key('Enter');
  assert.equal(await checked('fullscreen'),'true');
  assert.equal(await checked('startup'),'true');
  assert.deepEqual(await focused(),['reset','solid']);
  console.log('PASS visible keyboard focus and independent startup preference survive reset');
  await page.evaluate(()=>{window.hold=true});
  await key('Enter');
  await page.locator('#guard').focus();await key('Space');
  await page.evaluate(()=>release());
  assert.deepEqual(await focused(),['guard','solid']);
  assert.equal(await checked('guard'),'false');
  assert.equal(await page.evaluate(()=>calls.at(-1).v.guard),false);
  console.log('PASS delayed reset preserves a later edit and its keyboard focus');
  await page.evaluate(()=>{window.hold=true;window.onfocus()});
  await page.locator('#logoToggle').focus();await key('Space');
  await page.evaluate(()=>release());
  assert.equal(await checked('logoToggle'),'false');
  assert.equal(await page.evaluate(()=>calls.at(-1).op),'guideLogo');
  assert.deepEqual(errors,[]);
  console.log('PASS a delayed focus refresh completes before the next logo change');
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
