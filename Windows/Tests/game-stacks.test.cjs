// node Tests/game-stacks.test.cjs [path to Windows or Linux source]
// Supply fake catalog rows. No native operations, private profiles or network.
const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),vm=require('node:vm');
const ui=path.join(path.resolve(process.argv.slice(2).find(x=>!x.startsWith('--'))||path.join(__dirname,'..')),'ui');
const index=vm.runInNewContext(fs.readFileSync(path.join(ui,'game-stacks.js'),'utf8')+';gameStacks');
const rom=(id,file,platform='Switch')=>({kind:'rom',platform,online:true,id,path:file,
 name:path.basename(file).replace(/\.[^.]+$/,'').replace(/\[.*$/,'').trim()});
const disc=(id,n)=>rom(id,'PSX/Deep Orbit (USA) (Disc '+n+')/Deep Orbit (USA) (Disc '+n+').cue','PlayStation');
const set=[
 rom('dlc2','Extras/Ash Coast [Winter Lights] [010099990001B002][v0].nsp'),
 disc('two',2),
 rom('patch','Updates/Ash Coast [010099990001A800][v131072].nsp'),
 rom('dlc','DLC/Ash Coast [DLC Sky Islands] [010099990001B001][v0].nsp'),
 rom('base','Switch/Ash Coast [010099990001A000][v0].nsp'),
 disc('one',1),
 rom('solo','Switch/Sunward.xci'),
 rom('b2','Switch/North Wind (0100999900020000).nsp'),
 rom('p2','Switch/North Wind Update v1.0.1.nsp'),
 rom('c3','Switch/Cobalt Run.xci'),rom('s1','Switch/Cloud District.nsp'),
 rom('d3','Switch/Cobalt Run [DLC Pack 1].nsp'),rom('s2','Switch/Valley Crossing.nsp'),
 rom('s3','Switch/Torch Trail.nsp'),rom('s4','Switch/Golden Peak.nsp'),rom('s5','Switch/Arrow City.nsp'),
 rom('s6','Switch/Sand and Sea.nsp'),rom('s7','Switch/Bright Sky.nsp')
];
const ids=(model,id)=>Array.from(model.sets.get(id)||[],d=>d.g.id);
const run=rows=>index(rows);
const model=run(set);
assert.deepEqual(ids(model,'one'),['one','two']);
assert.deepEqual(ids(model,'dlc2'),['base','patch','dlc','dlc2']);
assert.deepEqual(ids(model,'b2'),['b2','p2']);
assert.deepEqual(ids(model,'d3'),['c3','d3']);
assert.equal(model.roles.size,5);
assert.equal(model.sets.get('solo'),undefined);
const odd=run([
 rom('d1','Games/Star (Disk 01 of 2).iso','Saturn'),
 rom('d2','Games/Star [CD2].iso','Saturn'),rom('pl','Games/Star.m3u','Saturn'),
 rom('t','Games/Star (Disc 3) (Track 1).bin','Saturn'),
 rom('f','Else/Star (Disc 4).iso','Saturn'),rom('ps','Games/Star (Disc 5).iso','PlayStation'),
 rom('e','Games/Star (Europe) (Disc 6).iso','Saturn'),
 rom('a','Title/Disc 1/Title.iso','Xbox'),rom('b','Title/Disc 2/Title.iso','Xbox'),
 rom('c','Game/Disc 1.cue','PlayStation'),rom('d','Game/Disc 2.cue','PlayStation'),
 rom('dup','Dup Disc 1.bin','Saturn'),rom('dup2','Dup Disc 1.cue','Saturn'),rom('dup3','Dup Disc 2.cue','Saturn'),
 rom('alt','Ash Coast [010099990002A000].nsp'),rom('base','Ash Coast [010099990001A000].nsp'),
 rom('unmatched','Ash Coast [010099990003A800].nsp'),rom('unknown','Ash Coast Update v2.nsp'),
 rom('bundle','Bundle [v1.2+2DLC].xci'),rom('v','Bundle v1.2.xci'),
 rom('base2','Backups/Ash Coast [010099990001A000].nsz'),rom('dlc','Extras/Item [010099990001b3e8].nsz'),
 rom('tool','Switch/Tool DLC.zip'),rom('standalone','Missing DLC 1.nsp')
]);
assert.deepEqual(ids(odd,'d1'),['pl','d1','d2']);
assert.deepEqual(ids(odd,'b'),['a','b']);
assert.deepEqual(ids(odd,'c'),['c','d']);
assert.deepEqual(ids(odd,'base'),['base','base2','dlc']);
for(const id of ['t','f','ps','e','dup','dup2','dup3','alt','unmatched','unknown','bundle','tool','standalone'])assert.ok(!odd.sets.has(id),id);
assert.deepEqual([...odd.roles.keys()].sort(),['dlc','standalone','unknown','unmatched']);
const extra=run([
 rom('g','Games/Race Day/Base.xci'),rom('u','Games/Race Day/Updates/Update v1.1.nsp'),
 rom('x','Games/Race Day/DLC/City Pass.nsp'),
 rom('ok','Games/Patch Quest.nsp'),rom('plus','Games/River [Base + Update + DLC].xci'),
 rom('conflict','Games/Race Day [0100999900200000].nsp'),
 rom('match','Cloud [0100999900120000].nsp'),rom('sameid','Cloud [DLC Pack] [0100999900120000].nsp')
]);
assert.equal(extra.roles.has('ok')||extra.roles.has('plus'),false);
assert.equal(extra.roles.get('sameid'),'dlc');
assert.deepEqual(ids(extra,'sameid'),['match','sameid']);
assert.deepEqual(ids(extra,'g'),['g','u','x']);
// Count insertions to catch repeated indexing of the same folder.
let inserts=0;
class CountingSet extends Set {
 add(value){inserts++;return super.add(value)}
}
const measured=vm.runInNewContext(fs.readFileSync(path.join(ui,'game-stacks.js'),'utf8')+';gameStacks',{Set:CountingSet});
const large=Array.from({length:160},(_,i)=>[
 rom('game'+i,'Games/Title '+i+'.xci'),rom('update'+i,'Games/Title '+i+' Update v1.nsp')
]).flat();
const grouped=measured(large);
for(let i=0;i<160;i++)assert.deepEqual(ids(grouped,'game'+i),['game'+i,'update'+i]);
assert.ok(inserts<=large.length*6,'Repeated folder indexing, '+inserts+' insertions for '+large.length+' files');
const nearby=run([
 rom('a','One/Cloud.xci'),rom('b','Two/Cloud.xci'),
 rom('u1','One/Cloud Update v2.nsp'),rom('u2','Two/Cloud Update v2.nsp'),
 rom('ambiguous','Three/Cloud Update v2.nsp')
]);
assert.deepEqual(ids(nearby,'a'),['a','u1']);
assert.deepEqual(ids(nearby,'b'),['b','u2']);
assert.equal(nearby.sets.has('ambiguous'),false);
console.log('PASS Shared folder indexing and independent matches for repeated names');
console.log('PASS explicit and sibling discs, title IDs, folder boundaries, playlists, aliases, ambiguous names and duplicates');
if(process.argv.includes('--model'))process.exit();
const {chromium}=require('playwright');
(async()=>{
 const browser=await chromium.launch({headless:true,executablePath:process.env.EDGE_EXE||
  path.join(process.env['ProgramFiles(x86)'],'Microsoft','Edge','Application','msedge.exe')});
 try{
  const page=await browser.newPage({viewport:{width:1440,height:810},serviceWorkers:'block'});
  const errors=[];page.on('pageerror',e=>{errors.push(e.message);console.error(e)});
  page.setDefaultTimeout(20000);
  await page.route('**/*',route=>{
   const u=new URL(route.request().url()),file=path.join(ui,u.pathname);
   if(u.origin!=='https://vibe-test.invalid'||!file.startsWith(ui)||!fs.existsSync(file))return route.abort();
   return route.fulfill({path:file});
  });
  await page.addInitScript(()=>{
   let recv;
   window.calls=[];
   window.chrome.webview={addEventListener:(type,cb)=>recv=cb,postMessage:msg=>{
    calls.push(msg);
    if(msg.op==='init')return;
    const response=msg.op==='integrate'?{saved:[]}:msg.op==='mediaBrowsers'?{installed:[],external:false}:{};
    queueMicrotask(()=>recv({data:{id:msg.id,response}}));
   }};
  });
  await page.goto('https://vibe-test.invalid/hub.html');
  await page.evaluate(games=>{
   const players={Switch:{exe:'mock.exe'},PlayStation:{exe:'mock.exe'}};
   window.profileScope='one';setLib({cfg:{setupVersion:1,players,overrides:{},sources:[]},checks:{Switch:true,PlayStation:true},games,systems:Object.keys(players)});
   useDb({current:'one',players:[{id:'one',name:'Nova',color:'#76ead3',autoCovers:false}]});
   document.body.classList.remove('picking');go('Library');
  },set);
  const grid=page.locator('main .grid .tile'),tile=id=>page.locator('main .grid [data-v="'+id+'"]');
  const rows=page.locator('[data-a=display-start]'),files=page.locator('[data-a=display-file]');
  const plays=()=>page.evaluate(()=>calls.filter(m=>m.op==='play').map(m=>m.game));
  const shot=async name=>{
   if(!process.env.VIBE_CAPTURE)return;
   await page.waitForTimeout(250);
   await page.screenshot({path:path.join(process.env.VIBE_CAPTURE,name+'.png')});
  };
  const close=()=>page.keyboard.press('Escape');
  const count=set.length-6;
  assert.equal(await grid.count(),count);
  assert.equal(await grid.locator('.dt-stack').count(),4);
  assert.equal(await tile('one').locator('b').innerText(),'Deep Orbit (USA)');
  assert.equal(await tile('base').locator('b').innerText(),'Ash Coast');
  await shot('Stacks');
  await tile('base').click();
  assert.equal(await rows.count(),1);assert.equal(await files.count(),3);
  assert.equal(await page.evaluate(()=>document.activeElement.dataset.v),'base');
  await shot('Switch');
  await files.nth(1).click();assert.ok(await files.nth(1).locator('.grow small').isVisible());
  assert.deepEqual(await plays(),[]);
  await rows.first().click();assert.deepEqual(await plays(),['base']);
  await tile('one').click();
  assert.deepEqual(await rows.evaluateAll(xs=>xs.map(x=>x.dataset.v)),['one','two']);
  if(process.env.VIBE_CAPTURE)await page.evaluate(()=>document.querySelector('#toast').classList.remove('show'));
  await shot('Discs');
  await page.keyboard.press('ArrowDown');await page.keyboard.press('Enter');
  assert.deepEqual(await plays(),['base','two']);
  await page.evaluate(()=>go('Library','All','','Sky Islands'));
  assert.equal(await grid.count(),1);assert.equal(await tile('base').count(),1);
  await page.evaluate(()=>{P.dock=['dlc'];P.fav=['two'];go('Home')});
  assert.equal(await page.locator('main .track [data-v=base]').count(),1);
  assert.equal(await page.locator('.platform[data-v=PlayStation] small').innerText(),'1 game');
  await page.evaluate(()=>go('Library','Favorites'));
  assert.equal(await tile('one').locator('.fav').count(),1);
  await page.evaluate(()=>{go('Library');act('bulk')});assert.equal(await grid.count(),set.length);
  await tile('patch').click();assert.equal(await page.locator('.chosen').count(),1);
  await page.evaluate(()=>{act('bulk');settings('Appearance')});
  await page.locator('[data-a=display-switch]').click();await close();
  assert.equal(await grid.count(),set.length-1);
  await tile('patch').click();assert.equal(await page.locator('[data-a=play]').count(),0);
  await close();
  await page.evaluate(()=>extraTools.launch(byID.dlc));
  assert.deepEqual(await plays(),['base','two']);await close();
  await page.evaluate(()=>{
   P.groupSwitch=true;P.hidden=['dlc'];P.log=[{id:'two',begin:150,seconds:21},{id:'one',begin:100,seconds:30}];
   setLib({...lib,games:G.map(g=>g.id==='base'?{...g,online:false}:g)});go('Library');
  });
  assert.deepEqual(await page.evaluate(()=>resumeGames().map(r=>r[0].id)),['two']);
  await page.evaluate(()=>{P.sort='Most played';render()});
  assert.equal(await grid.first().getAttribute('data-v'),'one');
  assert.equal(await tile('base').locator('.dt-count').innerText(),'3 files');
  await tile('base').click();assert.equal(await files.count(),2);assert.match(await rows.innerText(),/Offline/);await close();
  await page.evaluate(()=>go('Library','Offline'));assert.equal(await grid.count(),1);
  await page.evaluate(()=>{P.hidden=[];P.groupDiscs=false;go('Library')});assert.equal(await grid.count(),count+1);
  await page.evaluate(()=>{P.groupDiscs=true;P.layout='Posters';go('Library')});
  await page.setViewportSize({width:860,height:560});await tile('base').click();
  assert.equal(await page.evaluate(()=>dialog.scrollWidth<=dialog.clientWidth),true);
  await close();
  await page.evaluate(()=>go('Quick launch'));
  assert.equal(await page.locator('main [data-v=base]').count(),1);
  assert.deepEqual(errors,[]);
  console.log('PASS Library, Quick launch, search, favorites, select, offline, resume, keyboard, launch IDs, settings and add-on protection');
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
