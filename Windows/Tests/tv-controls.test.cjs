// Real TV view and segment code with deterministic feeds and a local video fixture.
const {chromium}=require('playwright'),fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');
const read=name=>fs.readFileSync(path.join(__dirname,'..','ui',name),'utf8');
let browser;
(async()=>{
 browser=await chromium.launch({executablePath:'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe',headless:true});
 const page=await browser.newPage({viewport:{width:1920,height:1080}});
 const errors=[],calls=[],reports=[];
 let command={};
 page.on('pageerror',e=>errors.push(e.message));
 const youtube='35ae969a-a7db-11ed-afa1-0242ac120002',twitch='c0f315f9-0992-4508-a061-f2738724c331';
 const prefs={cinema:true,start:true,shorts:true,sponsor:true,chapters:false,large:true,hideWatched:true,live:true,refresh:true};
 const video=(name,url,extra={})=>({name,contentType:1,url,id:{pluginID:youtube},duration:130,...extra});
 const results=[video('Regular','https://www.youtube.com/watch?v=abcdefghijk'),video('Short','https://www.youtube.com/shorts/ABCDEFGHIJK'),
   video('Regular','https://www.youtube.com/watch?v=Zbcdefghijk'),video('Seen','https://www.youtube.com/watch?v=Abcdefghijk',{metadata:{position:129}}),video('Channel','https://twitch.tv/channel',{id:{pluginID:twitch},isLive:true})];
 await page.route('**/*',r=>{
  const u=new URL(r.request().url());
  const send=json=>r.fulfill({json,headers:{'Access-Control-Allow-Origin':'*'}});
  if(u.hostname==='sponsor.ajay.app'){
   calls.push(u.pathname);
   return send([{videoID:'abcdefghijk',segments:[{category:'sponsor',actionType:'skip',segment:[5,10]},{category:'intro',actionType:'skip',segment:[15,20]}]}])
  }
  if(u.hostname==='emote.test')return r.fulfill({contentType:'image/svg+xml',body:'<svg xmlns="http://www.w3.org/2000/svg" width="20" height="20"><circle cx="10" cy="10" r="10"/></svg>'});
  if(u.hostname!=='127.0.0.1')return r.abort();
  if(u.pathname==='/web/')return r.fulfill({contentType:'text/html',body:'<!doctype html><head><script data-feed="All" data-options=\''+JSON.stringify(prefs)+'\' src="/web/tv.js"></script><link rel="stylesheet" href="/web/tv.css"></head><body><div id="root"><div class="root-content"></div><div class="droparea"></div></div></body>'});
  if(u.pathname==='/web/tv.js')return r.fulfill({contentType:'text/javascript',body:'const showPicture='+read('stream-picture.js')+';\nconst setupTVChat='+read('grayjay-chat.js')+';\nconst setupTVSegments=\n'+read('stream-features.js')+';\nconst setupTVSections='+read('grayjay-sections.js')+';\n'+read('grayjay-tv.js')});
  if(u.pathname==='/web/tv.css')return r.fulfill({contentType:'text/css',body:read('grayjay-tv.css')});
  if(u.pathname==='/web/vibe-source.json')return send({seq:0,source:'All',options:prefs});
  if(u.pathname.startsWith('/web/vibe-playback/')){
   const [item,state,audible,ack]=u.pathname.split('/').slice(3);
   reports.push({item,state,audible,ack});
   return send(command)
  }
  if(u.pathname==='/sources/SourcesEnabled')return send([{id:youtube},{id:twitch}]);
  if(u.pathname==='/subscriptions/SubscriptionsLoad')return send({results,hasMore:false});
  return r.abort()
 });
 await page.addInitScript(()=>{
  window.WebSocket=class {
   constructor(){window.chatSocket=this;queueMicrotask(()=>this.onopen?.())}
   sendBatch(payload){this.onmessage({target:this,data:JSON.stringify({type:'LiveEvents',payload})})}
   close(){this.closed=true;this.onclose?.()}
  };
 });
 await page.goto('http://127.0.0.1:8023/web/');
 const cards=page.locator('.vt-card');
 await cards.first().waitFor({timeout:4000});
 assert.deepEqual(await page.locator('.vt-title').allTextContents(),['Channel','Regular','Regular']);
 assert.equal(await page.locator('.vt-grid').evaluate(e=>getComputedStyle(e).gridTemplateColumns.split(' ').length),3);
 await cards.last().focus();
 prefs.live=false;await page.evaluate(()=>window.dispatchEvent(new Event('focus')));
 await page.waitForFunction(()=>document.querySelector('.vt-title').textContent==='Regular',null,{timeout:3600});
 assert.equal(await cards.nth(1).evaluate(card=>card===document.activeElement),true);
 await cards.last().focus();
 prefs.live=true;await page.evaluate(()=>window.dispatchEvent(new Event('focus')));
 await page.waitForFunction(()=>document.querySelector('.vt-title').textContent==='Channel',null,{timeout:3600});
 await page.evaluate(()=>{
  document.querySelector('.vt-card').focus();
  document.querySelector('.droparea').ondrop=e=>{
   e.preventDefault();
   document.querySelector('.root-content').remove();
   const frame=document.createElement('div'),v=document.createElement('video');
   frame.appendChild(v);document.querySelector('#root').appendChild(frame);
   Object.defineProperties(v,{videoWidth:{value:320},readyState:{writable:true,value:4},ended:{writable:true,value:false},duration:{value:130},paused:{writable:true,value:true},currentTime:{writable:true,value:6}});
   v.play=async()=>{v.paused=false};v.pause=()=>{v.paused=true};
   v.dispatchEvent(new Event('loadeddata'));
  }
 });
 await page.keyboard.press('ArrowRight');await page.keyboard.press('Enter');
 const v=page.locator('video');
 await page.waitForFunction(()=>document.querySelector('video')?.currentTime===10,null,{timeout:5000});
 assert.deepEqual(await v.evaluate(e=>[e.paused,e.clientWidth,e.clientHeight]),[false,1920,1080]);
 assert.equal(calls.length,1);assert.match(calls[0],/^\/api\/skipSegments\/[0-9a-f]{4}$/);
 await page.getByRole('button',{name:'Undo'}).click();await page.waitForTimeout(550);
 assert.equal(await v.evaluate(e=>e.currentTime),6);
 await v.evaluate(e=>e.currentTime=16);await page.waitForTimeout(550);
 assert.equal(await v.evaluate(e=>e.currentTime),16);
 prefs.chapters=true;prefs.cinema=false;
 await page.evaluate(()=>window.dispatchEvent(new Event('focus')));
 await page.waitForFunction(()=>document.querySelector('video').currentTime===20,null,{timeout:5000});
 assert.equal(await page.locator('.vt-cinema').count(),0);
 async function reported(state,ack='-'){
  for(let i=0;i<75;i++){
   const msg=reports.at(-1);
   if(msg?.state===state&&msg.ack===ack)return msg;
   await page.waitForTimeout(45)
  }
  throw Error(JSON.stringify({state,ack,last:reports.slice(-2)}))
 }
 const {item}=await reported('playing');assert.match(item,/^[a-f0-9]{32}$/);
 // Simulate an embedded player with a transformed ancestor and floating
 // controls, even when the user normally leaves chat visible.
 await v.evaluate(e=>{
  e.parentElement.style='transform:translate(42px,18px);contain:paint;width:280px;height:140px;overflow:hidden';
  e.parentElement.insertAdjacentHTML('beforeend','<button id="hud" style="position:fixed;z-index:2147483647">Player controls</button>');
  document.body.insertAdjacentHTML('beforeend','<aside id="chat">Live comments</aside>');
 });
 await page.keyboard.press('F8');
 const panel=page.locator('.vt-chat-panel');
 await panel.waitFor({timeout:2200});
 await page.evaluate(()=>chatSocket.sendBatch([{type:1,name:'Viewer',message:'<img onerror="fail()"> Hello!'}]));
 assert.equal(await panel.locator('.vt-chat-list p').count(),1);
 assert.equal(await panel.locator('img').count(),0);
 await page.evaluate(()=>{
  chatSocket.sendBatch([{type:1,name:'Viewer',message:'__emoji_1234__ hello'}]);
  chatSocket.sendBatch([{type:4,emojis:{emoji_1234:'https://emote.test/wave'}}]);
 });
 await panel.locator('img').waitFor({timeout:2200});
 assert.doesNotMatch(await panel.textContent(),/__emoji_/);
 assert.equal(Math.round((await v.boundingBox()).width+(await panel.boundingBox()).width),1920);
 assert.equal(await page.locator('#chat').isVisible(),false);
 await page.keyboard.press('ArrowRight');
 assert.equal((await v.boundingBox()).width,1920);
 assert.match(await panel.evaluate(e=>getComputedStyle(e).backgroundColor),/rgba\(0, 0, 0, 0\.6\)/);
 await page.keyboard.press('c');assert.equal(await panel.isVisible(),false);
 await page.keyboard.press('F8');assert.equal(await panel.isVisible(),true);
 command={pip:true};
 await page.setViewportSize({width:461,height:259});
 await page.waitForSelector('video[data-vibe-frame]');
 for(const [width,height] of [[461,259],[595,335],[1920,1080]]){
  await page.setViewportSize({width,height});
  await page.waitForTimeout(750);
  assert.deepEqual(await v.boundingBox(),{x:0,y:0,width,height});
  assert.equal(await v.evaluate(e=>getComputedStyle(e).objectFit),'contain');
  assert.equal(await page.locator('#chat').isVisible(),false);
  assert.equal(await page.locator('#hud').isVisible(),false);
  assert.equal(await panel.isVisible(),false);
  assert.equal(await page.getByRole('button',{name:'Undo'}).count(),0);
 }
 command={pip:false};
 await panel.waitFor({state:'visible',timeout:3000});
 assert.equal(await page.locator('#hud').isVisible(),false);
 await page.getByRole('button',{name:'Show chat beside video'}).focus();
 await page.keyboard.press('Enter');
 assert.equal(Math.round((await v.boundingBox()).width+(await panel.boundingBox()).width),1920);
 assert.equal(await v.evaluate(e=>e.paused),false);
 await page.getByRole('button',{name:'Hide chat'}).focus();
 await page.keyboard.press('Space');
 assert.equal((await v.boundingBox()).width,1920);
 assert.equal(await panel.isVisible(),false);
 assert.equal(await v.evaluate(e=>e.paused),false);
 assert.equal(await page.locator('.vt-cinema').count(),0);
 console.log('PASS tiles to full video, side panel, transparent overlay, controller, pointer, plain text, PiP and restoration');
 await v.evaluate(e=>{e.muted=true;document.hasFocus=()=>false;e.readyState=1;e.dispatchEvent(new Event('waiting'))});
 assert.equal((await reported('waiting')).audible,'0');
 command={id:'a'.repeat(32),action:'pause',item,ttl:1600};
 await reported('paused',command.id);
 await v.evaluate(e=>{e.readyState=4;e.dispatchEvent(new Event('loadstart'))});
 const changed=await reported('paused');
 assert.notEqual(changed.item,item);
 command={id:'b'.repeat(32),action:'play',item,ttl:1600};
 await page.waitForTimeout(900);
 assert.equal(await v.evaluate(e=>e.paused),true);
 command={...command,item:changed.item};
 await reported('playing',command.id);
 await v.evaluate(e=>{e.ended=true;e.dispatchEvent(new Event('ended'))});
 assert.equal((await reported('idle')).item,'-');
 console.log('PASS muted and buffering video, background play/pause, changed source rejects stale command, ended state');
 assert.deepEqual(errors,[]);
 console.log('PASS feed filters, large thumbnails, live first, full-screen playback, hashed SponsorBlock requests, Undo, chapter toggle and live preference updates')
})().catch(e=>{console.error(e);process.exitCode=1}).finally(()=>browser?.close());
