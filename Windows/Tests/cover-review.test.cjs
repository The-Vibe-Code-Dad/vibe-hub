// Run with Node, Edge and Playwright. Set VIBE_TEST_INSTALLED to check an installed build.
// All player data, catalogue responses and artwork stay inside the test page.
'use strict';
const assert=require('node:assert/strict'),path=require('node:path'),fs=require('node:fs');
const {chromium}=require(require.resolve('playwright',{paths:[__dirname,path.dirname(process.execPath)]}));
const ui=path.resolve(process.env.VIBE_TEST_INSTALLED||path.join(__dirname,'..'),'ui');
const origin='https://covers.test.invalid';
function bridge(){
 let receive;
 window.calls=[];
 window.chrome.webview={
  addEventListener(_,fn){receive=fn},
  postMessage(msg){
   calls.push(structuredClone(msg));
   const send=(response,error)=>queueMicrotask(()=>receive({data:{id:msg.id,response,error}}));
   if(msg.op==='init')return;
   if(msg.op==='save'&&window.failSave){window.failSave=false;return send(null,'Save failed')}
   if(msg.op!=='integrate')return send(true);
   switch(msg.cmd){
    case 'status':return send({saved:[]});
    case 'index':return send(G.map(g=>g.name));
    case 'steam':
     if(window.holdSearch){window.failSearch=()=>send(null,'Old request failed');return}
     return send([{id:12,name:msg.term}]);
    case 'info':return send({short_description:'Description',background:'test.jpg'});
    case 'picture':return send({key:'image'+calls.length,src:document.createElement('canvas').toDataURL()});
    case 'keep':
     if(window.holdKeep){window.finishKeep=()=>send('/media/late.png');return}
     return send('/media/'+msg.value+'.png');
    default:return send(null,'Unexpected command '+msg.cmd);
   }
  }
 };
}
(async()=>{
 const browser=await chromium.launch({executablePath:process.env.EDGE_EXE||path.join(process.env['ProgramFiles(x86)'],'Microsoft/Edge/Application/msedge.exe'),headless:true,args:['--disable-background-networking','--disable-gpu']});
 try{
  const page=await browser.newPage({viewport:{width:1280,height:800},serviceWorkers:'block'});
  page.setDefaultTimeout(4000);
  const errors=[];page.on('pageerror',e=>errors.push(e.message));
  await page.route('**/*',route=>{
   const url=new URL(route.request().url()),file=path.join(ui,url.pathname);
   if(url.origin!==origin||!file.startsWith(ui+path.sep)||!fs.existsSync(file))return route.abort();
   return route.fulfill({path:file})
  });
  await page.addInitScript(bridge);
  await page.goto(origin+'/hub.html');
  const open=count=>page.evaluate(count=>{
   window.profileScope='test';
   const games=Array.from({length:count},(_,n)=>({id:'g'+n,name:'Example '+n,platform:'Game Boy',kind:'rom',online:true,path:'example'+n+'.gb',shots:[]}));
   games.push({...games[0],id:'local',art:'/media/local.png'},{...games[0],id:'hidden'},{...games[0],id:'offline',online:false});
   setLib({cfg:{setupVersion:1,players:{},overrides:{},sources:[]},games,systems:[],warnings:[],apps:[]});
   useDb({current:'test',players:[{id:'test',name:'Alex',hidden:['hidden']}]});
   document.body.classList.remove('picking');go('Home');settings('Integrations');
  },count);
  const button=(cmd,v)=>page.locator('.dialog [data-a="connect-'+cmd+'"]'+(v===undefined?'':'[data-v="'+v+'"]'));
  const click=(cmd,v)=>button(cmd,v).first().click();
  const back=()=>page.evaluate(()=>control('b'));
  const view=()=>page.evaluate(()=>modal);
  const focused=()=>page.evaluate(()=>[document.activeElement.dataset.a,document.activeElement.dataset.v]);
  const title=async n=>{
   assert.equal(await view(),'catalogue');
   assert.equal(await page.locator('#coverTitle').inputValue(),'Example '+n);
   assert.deepEqual(await focused(),['connect-lookup','']);
  };
  const preview=async()=>{await click('lookup');await click('match');await button('keep').waitFor()};
  await open(15);await click('review');await click('review','1');await click('reviewgame','g13');
  await click('source','steam');await preview();await click('again');await preview();await click('keep');
  await title(14);
  assert.equal(await page.evaluate(()=>P.meta.g13.coverSource),'Steam');
  await back();assert.equal(await view(),'unmatched');
  assert.deepEqual(await focused(),['connect-reviewgame','g14']);
  assert.equal(await button('reviewgame','g13').count(),0);
  await click('reviewgame','g14');await preview();await click('keep');await title(0);
  console.log('PASS next search, provider changes, search again, page and focus restoration, wraparound');

  await open(3);await click('review');await click('reviewgame','g0');
  await click('skip');await title(1);
  await click('slot','desc');await preview();await click('keep');await title(1);
  assert.equal(await page.evaluate(()=>P.meta.g1.desc),'Description');
  await preview();await page.evaluate(()=>window.failSave=true);await click('keep');
  assert.equal(await view(),'artPreview');assert.equal(await page.evaluate(()=>P.meta.g1.art),undefined);
  await click('keep');await title(2);
  await preview();await click('keep');assert.equal(await view(),'unmatched');
  assert.deepEqual(await button('reviewgame').evaluateAll(nodes=>nodes.map(n=>n.dataset.v)),['g0']);
  await click('reviewgame','g0');await preview();await click('keep');
  assert.equal(await view(),'settings');
  assert.equal(await page.locator('[data-result]').innerText(),'All available games have covers');
  assert.deepEqual(await page.evaluate(()=>Object.keys(calls.filter(c=>c.op==='save').at(-1).v.meta).sort()),['g0','g1','g2']);
  console.log('PASS skip, other media, failed save and retry, completion, local/hidden/offline exclusions');

  await page.evaluate(()=>details('g0','Media'));await click('choose');await preview();await click('keep');
  assert.equal(await view(),'details');assert.equal(await page.evaluate(()=>gameTab),'Media');
  await open(2);await click('review');await click('reviewgame','g0');
  await click('source','steam');await page.evaluate(()=>window.holdSearch=true);
  await page.locator('#coverTitle').press('Enter');
  await click('skip');await title(1);await page.evaluate(()=>failSearch());
  assert.equal(await page.locator('[data-candidates]').innerText(),'');
  await back();await click('reviewgame','g0');await preview();
  await page.evaluate(()=>{window.holdKeep=true});await click('keep');await back();await back();
  await page.evaluate(()=>finishKeep());assert.equal(await view(),'unmatched');
  assert.equal(await page.evaluate(()=>P.meta.g0),undefined);
  assert.deepEqual(errors,[]);
  console.log('PASS single-game editing and Back while saving');
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
