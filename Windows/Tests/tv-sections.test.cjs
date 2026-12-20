// Exercise the production TV UI against deterministic Grayjay responses.
const {chromium}=require('playwright'),fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');
const read=f=>fs.readFileSync(path.join(__dirname,'..','ui',f),'utf8');
const youtube='35ae969a-a7db-11ed-afa1-0242ac120002',twitch='c0f315f9-0992-4508-a061-f2738724c331',kick='4a78c2ff-c20f-43ac-8f75-34515df1d320';
const plugins=[{id:youtube,name:'YouTube'},{id:twitch,name:'Twitch'},{id:kick,name:'Kick'},{id:'extra-tv',name:'Other TV'}];
const video=(name,pluginID,isLive=false)=>({name,isLive,contentType:1,url:'https://example.test/'+encodeURIComponent(name),id:{pluginID},duration:isLive?0:750,viewCount:21523,author:{name:'Example channel'},dateTime:Date.now()/1000-1234});
const feeds=[video('Recorded',youtube),video('Stream',twitch,true),video('Racing',kick,true),video('Concert','extra-tv')];
const prefs={start:true,live:true,refresh:true};
let browser,layout={},reject=false,feed='All',seq=0,service='All',available=plugins,following=feeds;
(async()=>{
 browser=await chromium.launch({executablePath:'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe',headless:true});
 const page=await browser.newPage({viewport:{width:1600,height:900}});
 page.setDefaultTimeout(4500);
 const errors=[],calls=[],assets=process.env.VIBE_TV_ASSETS;
 page.on('pageerror',e=>{errors.push(e.message);console.error(e.message)});
 await page.route('**/*',r=>{
  const u=new URL(r.request().url()),p=u.pathname;
  const send=json=>r.fulfill({json});
  if(u.hostname!=='127.0.0.1')return r.abort();
  if(p==='/web/')return r.fulfill({contentType:'text/html',body:'<!doctype html><head><meta charset="utf-8">'+(assets?'<link rel="stylesheet" href="/web/assets/'+fs.readdirSync(path.join(assets,'wwwroot/web/assets')).filter(n=>/^index-.*\.css$/.test(n)).sort((a,b)=>fs.statSync(path.join(assets,'wwwroot/web/assets',b)).size-fs.statSync(path.join(assets,'wwwroot/web/assets',a)).size)[0]+'">':'')+'<link rel="stylesheet" href="/web/tv.css"><script data-feed="'+feed+'" data-save="/web/save" data-sections=\''+JSON.stringify(layout)+'\' data-options=\''+JSON.stringify(prefs)+'\' src="/web/tv.js"></script></head><body><div id="root"><div class="root-content"></div></div></body>'});
  if(p==='/web/tv.js')return r.fulfill({contentType:'text/javascript',body:'const showPicture='+read('stream-picture.js')+';\nconst setupTVChat='+read('grayjay-chat.js')+';\nconst setupTVSections='+read('grayjay-sections.js')+';\n'+read('grayjay-tv.js')});
  if(p==='/web/tv.css')return r.fulfill({contentType:'text/css',body:read('grayjay-tv.css')});
  if(assets&&p==='/web/grayjay.png')return r.fulfill({path:path.join(assets,'grayjay.png')});
  if(assets&&p.startsWith('/web/assets/'))return r.fulfill({path:path.join(assets,'wwwroot/web/assets',path.basename(p))});
  if(p==='/web/vibe-source.json')return send({seq,source:service,options:prefs});
  if(p.startsWith('/web/vibe-playback/'))return send({});
  if(p==='/web/save'){
   if(reject)return send({saved:false});
   const [start,order]=r.request().headers()['x-vibe-sections'].split('|'),items=order.split(',');
   layout={start,order:items.map(x=>x.replace(/^-/,'') ),hidden:items.filter(x=>x.startsWith('-')).map(x=>x.slice(1))};
   return send({saved:true})
  }
  calls.push(p);
  if(p==='/sources/SourcesEnabled')return send(available);
  if(p==='/subscriptions/SubscriptionsLoad')return send({results:following});
  if(p==='/home/HomeLoad')return send({results:feeds});
  if(p==='/search/SearchLoadLazy')return send({results:feeds});
  if(p==='/watchlater/GetAll')return send([feeds[0]]);
  if(p==='/history/HistoryLoad')return send({results:[{video:feeds[1],position:25}]});
  return r.abort()
 });
 const key=k=>page.keyboard.press(k),btn=name=>page.getByRole('button',{name,exact:true});
 const check=async name=>{await page.waitForFunction(n=>document.querySelector('nav [aria-pressed=true]')?.dataset.tab===n&&!document.querySelector('nav').hasAttribute('aria-busy'),name)};
 const snap=async name=>{if(process.env.VIBE_CAPTURE){await page.waitForTimeout(280);await page.screenshot({path:path.join(process.env.VIBE_CAPTURE,name+'.png')})}};
 const titles=()=>page.locator('.vt-title').allTextContents();
 const editor=page.locator('.vt-editor'),focused=()=>page.evaluate(()=>document.activeElement.getAttribute('aria-label'));
 const visible=()=>page.locator('.vt-links button').evaluateAll(bs=>bs.map(b=>b.dataset.tab));
 await page.goto('http://127.0.0.1:8023/web/');
 await check('Following');
 assert.deepEqual(await titles(),['Stream','Racing','Recorded','Concert']);
 assert.equal(calls.includes('/home/HomeLoad'),false);
 await snap('grid');await key('ArrowLeft');assert.equal(await focused(),'Following');await snap('sidebar');
 await page.keyboard.down('Enter');await editor.waitFor();await page.keyboard.up('Enter');
 assert.equal(await focused(),'Hide Following');
 await snap('sections');
 await key('ArrowDown');await key('ArrowRight');await key('ArrowRight');await key('Enter');
 assert.equal(await focused(),'Move Live now up');
 await key('ArrowLeft');await key('Enter');
 await btn('Hide Kick').click();await btn('Save').click();await check('Live');
 assert.deepEqual((await visible()).slice(0,2),['Live','Following']);
 assert.equal((await visible()).includes('Kick'),false);
 assert.deepEqual(await titles(),['Stream','Racing']);
 await page.reload();await check('Live');assert.equal((await visible()).includes('Kick'),false);
 console.log('PASS Following startup, live first, hold, move, set start, hide and relaunch');
 feed='Kick';await page.reload();await check('Kick');assert.deepEqual(await titles(),['Racing']);
 service='All';seq++;await page.evaluate(()=>window.dispatchEvent(new Event('focus')));await check('Live');
 assert.equal((await visible()).includes('Kick'),false);
 await key('ArrowLeft');await key('ArrowDown');assert.equal(await focused(),'Following');
 await key('Enter');await check('Following');await key('ArrowUp');
 await key('ArrowRight');await key('Enter');assert.deepEqual(await titles(),['Stream','Racing']);
 await key('ArrowRight');await key('Enter');assert.deepEqual(await titles(),['Recorded','Concert']);
 await key('ArrowDown');await key('Escape');assert.equal(await focused(),'Following');
 await btn('Other TV').click();await check('p_extra-tv');assert.deepEqual(await titles(),['Concert']);
 await key('/');await page.keyboard.type('Music');await key('Enter');await check('p_extra-tv');
 assert.deepEqual(await titles(),['Concert']);await key('Escape');await check('p_extra-tv');
 await btn('History').click();await check('History');assert.deepEqual(await titles(),['Stream']);
 await btn('Watch later').click();await check('Later');assert.deepEqual(await titles(),['Recorded']);
 console.log('PASS direct service override, return to startup section, TV filters, plugin, search, history and watch later');
 await btn('Edit sections').click();await btn('Reset to defaults').click();await key('Escape');
 assert.equal(layout.start,'Live');assert.equal((await visible()).includes('Kick'),false);
 await btn('Edit sections').click();await btn('Show Kick').click();await btn('Hide Live now').click();
 assert.equal(await btn('Start on Following').getAttribute('aria-pressed'),'true');
 reject=true;await btn('Save').click();await page.getByText('Couldn’t save. Try again.').waitFor();assert.equal(layout.start,'Live');
 reject=false;await btn('Save').click();await check('Following');assert.ok((await visible()).includes('Kick'));
 await btn('Following').click({button:'right'});await editor.waitFor();await btn('Reset to defaults').click();
 for(const [width,height] of [[1280,720],[1920,1080],[1024,768],[2560,1080]]){
  await page.setViewportSize({width,height});await key('End');
  assert.equal(await focused(),'Save');
  assert.equal(await page.evaluate(()=>[...document.querySelectorAll('.vt-editor,.vt-row,.vt-action,.vt-editor-foot')].every(el=>el.scrollWidth<=el.clientWidth+2)),true);
  await key('Home');await snap('editor-'+width)
 }
 await btn('Save').click();await editor.waitFor({state:'hidden'});
 assert.equal(layout.start,'Following');assert.deepEqual(layout.hidden,[]);
 console.log('PASS cancel, hidden startup fallback, failed save and retry, pointer edit, reset and four editor layouts');
 await btn('Edit sections').click();await btn('Start on Other TV').click();await btn('Save').click();await check('p_extra-tv');
 feed='All';seq=0;await page.reload();await check('p_extra-tv');assert.deepEqual(await titles(),['Concert']);
 available=plugins.slice(0,3);following=[];await page.reload();await check('Following');
 assert.equal(await focused(),'Following');assert.match(await page.locator('.vt-note').textContent(),/Follow channels/);
 await key('ArrowDown');await key('Enter');await check('Live');assert.deepEqual(await titles(),['Stream','Racing']);
 assert.deepEqual(errors,[]);
 console.log('PASS disabled plugin fallback, empty Following and remote navigation out')
})().catch(e=>{console.error(e);process.exitCode=1}).finally(()=>browser?.close());
