// Run with Node 20+, Playwright and Edge. No VibeHub process or user data needed.
// node launch-pip.test.cjs [path-to-VibeHub-root] [--baseline]
// --baseline asserts the original 2.10.1 defects. Omit it to test a repair.
'use strict';
const fs = require('node:fs');
const path = require('node:path');
const assert = require('node:assert/strict');
const { chromium } = require(require.resolve('playwright', {
  paths: [__dirname, process.cwd(), path.dirname(process.execPath)]
}));
const args = process.argv.slice(2);
const baseline = args.includes('--baseline');
const root = path.resolve(args.find(a => !a.startsWith('--')) ||
  path.join(__dirname, '..'));
const version = fs.readFileSync(path.join(root,'VERSION'),'utf8').trim();
const browserPath = process.env.EDGE_EXE ||
  path.join(process.env['ProgramFiles(x86)'] || 'C:/Program Files (x86)','Microsoft','Edge','Application','msedge.exe');
const linux=fs.existsSync(path.join(root,'linux','app.py'));
const origin = 'https://vibe-test.invalid';
const files = new Map();
for (const name of fs.readdirSync(path.join(root,'ui'))) {
  if (/^[\w.-]+\.(?:js|css|svg|woff2)$|^(?:guide|hub)\.html$/.test(name))
    files.set('/'+name, fs.readFileSync(path.join(root,'ui',name)));
}
const types = {html:'text/html', js:'text/javascript', css:'text/css', woff2:'font/woff2', svg:'image/svg+xml'};
const owner = 'test-profile', id = 'fixture-01', platform = 'Game Boy';
const candidate = {
  key:'gambatte-test',title:'RetroArch · Gambatte',installed:true,
  note:'Core found · Z:\\Demo Player\\gambatte_libretro.dll\nZ:\\Demo Player\\retroarch.exe\nSupported formats · GB|GBC|DMG',
  player:{exe:'Z:\\Demo Player\\retroarch.exe',args:'-L "Z:\\Demo Player\\gambatte_libretro.dll" "{rom}"'}
};
function library(mode) {
  const cfg = {players:{},overrides:{},sources:[],launchers:[],manual:[],labels:{},setupVersion:1};
  const checks = {};
  const rom = {id,name:'Sample Yellow (Test + Demo)',platform,kind:'rom',online:mode!=='offline',
    path:'Z:\\Fixture Games\\Sample Yellow (Test + Demo).gb',art:'',logo:'',summary:'',shots:[],added:1};
  const listed = mode==='empty' ? [] : [candidate];
  if(mode==='install')listed.splice(0,1,{key:'install-key',title:'RetroArch · Gambatte',recommended:true,installed:false,install:true,
    status:'Supported · Core checked',note:'RetroArch 1.22.2\nLibretro 1.22.2 core pack · Cached after download\n433 MB · SHA-256 checked before use'});
  if (['ready','stale','coreless','override','checkpoint','hardcore','watch'].includes(mode)) {
    cfg.players[platform]={...candidate.player};
    checks[platform]=mode!=='stale';
    if (mode==='coreless') cfg.players[platform].args='"{rom}"';
    if (mode==='override') {
      cfg.overrides[id]={exe:'Z:\\Gone\\mgba.exe',args:'"{rom}"'};
      checks[id]=false;
    }
  }
  return {cfg,checks,games:[rom],suggestions:{[platform]:listed},systems:[platform],
    apps:[{title:'RetroArch',emulator:true,path:candidate.player.exe}],warnings:[],counts:{},review:{}};
}
function guideState() {
  const sound={available:true,muted:false,mixed:false,level:60};
  return {active:true,corner:0,size:1,picture:'none',parked:false,checkpoint:true,
    game:'game-window',video:'video-window',tracked:true,managed:true,gameName:'Sample Yellow',
    videoName:'Test stream',mediaName:'Test stream',target:'Game',display:'Screen 1',family:'xbox',
    audio:{game:{...sound},media:{...sound},discord:{available:false,level:null}},
    music:{sessions:[]},warning:''};
}
// This stub only supplies state and records intents. No native operation is passed through.
function installBridge({init,entry,checkpoint}) {
  const log=window.testCalls=[];
  const listeners=[];
  const send=data=>listeners.forEach(f=>f({data:structuredClone(data)}));
  window.fakePad=key=>send({key});
  window.chrome=window.chrome||{};
  window.chrome.webview={
    addEventListener(type,fn){if(type==='message') listeners.push(fn)},
    postMessage(msg) {
      log.push(structuredClone(msg));
      let response=null,error;
      switch(msg.op) {
        case 'emulatorCare':{
          const lib=entry.library,sys=msg.system||'Game Boy',current=lib.cfg.players[sys],choice=lib.suggestions[sys][0];
          if(msg.profile!==entry.players.current){error='Wrong player';break}
          if(msg.cmd==='review'){
            response={key:'reviewed',plan:{system:msg.system,items:[{title:'RetroArch · Gambatte',component:'gambatte',source:'buildbot.libretro.com',system:sys,version:'1.22.2'}],
              manual:['Other'],bytes:438000000,available:!!current,current,defaults:current,sameProgram:true,supported:true,automatic:!!window.testPreset}};
            break
          }
          if(msg.key!=='reviewed'){error='Stale plan';break}
          if(window.failCare){error='Network interrupted';break}
          if(window.waitCare){window.waitId=msg.id;send({emulatorProgress:'Checking core · 25%'});return}
          if(msg.cmd==='controls')window.testPreset=!window.testPreset;
          response=msg.wizard?structuredClone(lib):lib;
          if(msg.cmd==='setup'){
            response.cfg.players[sys]={exe:'Z:\\Tests\\retroarch.exe',args:'"{rom}"'};
            response.suggestions[sys]=[{...choice,installed:true,install:false,player:response.cfg.players[sys],current:true}]
          }
          break;
        }
        case 'installPlayer':{
          const lib=entry.library,sys=msg.system;
          if(msg.key!=='install-key'||msg.profile!==entry.players.current)error='Invalid install';
          else if(window.denyInstall)error='Download failed SHA-256 verification.';
          else if(window.waitInstall){window.waitId=msg.id;send({emulatorProgress:'Downloading core pack · 42%'});return}
          else{
            const picked={exe:'Z:\\Apps\\retroarch.exe',args:'-L "core" "{rom}"'};
            lib.cfg.players[sys]=picked;lib.checks[sys]=true;
            lib.suggestions[sys]=[{...lib.suggestions[sys][0],player:picked,install:false,installed:true,current:true}];
            response=lib;
          }
          break;
        }
        case 'setup':{
          if(msg.cmd==='stopScan'){send({id:window.waitId,response:null});break}
          const l=entry.library;
          const cfg={...structuredClone(l.cfg),programFolders:[]};
          const choice=structuredClone(l.suggestions['Game Boy'][0]);
          if(msg.cmd==='install'){
            choice.install=false;choice.installed=true;choice.player={exe:'Demo',args:'Demo'};
            cfg.players['Game Boy']=choice.player;
          }
          const deck='F:\\Emulation\\roms';
          if(msg.cmd==='deck'&&msg.expected===deck)cfg.sources.push({path:deck,deep:true});
          response={deck,cfg,pending:[],apps:[],review:0,matches:[{system:'Game Boy',online:1,rom:true,count:1,choices:[choice]}]};
          break;
        }
        case 'init':response=init;break;
        case 'mediaBrowsers':response={installed:[],external:false};break;
        case 'openMedia':response={engine:'Built-in'};break;
        case 'mediaCommand':response=true;break;
        case 'enterProfile':response=entry;break;
        case 'resumeMeta':response=checkpoint;break;
        case 'extras': {
          const lib=entry.library,game=lib.games.find(g=>g.id===msg.game);
          const option=lib.suggestions[game?.platform]?.find(o=>o.key===msg.key&&o.installed);
          if(msg.cmd!=='override'||msg.profile!==entry.players.current||!option?.player)
            error='Invalid choice or player';
          else {
            lib.cfg.overrides[game.id]=option.player;
            lib.checks[game.id]=true;
            response=lib;
          }
          break;
        }
        case 'save':case 'dismiss':case 'play':case 'guide':break;
        case 'guideAction':
          if(msg.action==='layout')init.picture=msg.key;
          if(msg.action==='corner'||msg.action==='size')init[msg.action]=msg.value;
          if(msg.action==='release')init.picture='none';
          response=init;
          break;
        default:error='Unexpected request '+msg.op;
      }
      queueMicrotask(()=>send({id:msg.id,response,error}));
    }
  };
}
async function openFixture(context,mode) {
  const guide=mode==='guide'||mode==='videoGuide';
  const profile={id:owner,name:'Test player',face:0,hardcore:mode==='hardcore'};
  if(mode==='watch')profile.services=[{id:'media-demo',name:'Demo',mode:'Built-in',browser:'Any',
    keys:'Standard',url:'https://video.example.invalid/'}];
  const page=await context.newPage();
  const errors=[];
  page.on('pageerror',e=>errors.push(e.message));
  page.setDefaultTimeout(3000);
  await page.addInitScript(installBridge,{
    init:guide?{...guideState(),...(mode==='videoGuide'?{game:null,target:'Test stream'}:{})}:
      {roster:[profile],full:true,launchFull:true,nativeStates:true,version},
    entry:{players:{current:owner,players:[profile]},running:[],library:library(mode)},
    checkpoint:mode==='checkpoint'?{[id]:{mode:'retro',save:1600000000000,shared:false}}:{}
  });
  await page.goto(origin+'/'+(guide?'guide':'hub')+'.html');
  if (!guide) {
    await page.locator('.player-card[data-a="switch"]').click();
    if(mode==='watch')return {page,errors};
    if (mode==='offline') await page.locator('[data-a="nav"][data-v="Library"]').first().click();
    const tile=page.locator('main [data-a="game"][data-v="'+id+'"]').first();
    await tile.click({button:'right'});
    if(mode!=='offline')await page.locator('.dialog [data-a="quickOptions"]').click();
    await page.locator('.dialog .detail').waitFor();
    await page.evaluate(()=>window.testCalls.length=0);
  }
  return {page,errors};
}
const calls=page=>page.evaluate(()=>window.testCalls);
const key=(page,k)=>page.evaluate(k=>window.fakePad(k),k);
const primary=page=>page.locator('.dialog .detail button.primary').first();
const describeDialog=page=>page.evaluate(()=>({
  title:document.querySelector('#dialog-title')?.innerText||'',
  text:document.querySelector('.dialog')?.innerText||'',
  focus:document.activeElement.dataset.a,
  action:document.querySelector('.detail button.primary')?.dataset.a
}));
const plays=log=>log.filter(a=>a.op==='play');
async function pressPrimary(page,pad=false) {
  if (pad) {
    await primary(page).focus();
    await key(page,'a');
  } else await primary(page).click();
}
async function checkBlocked(page,mode) {
  const before=await describeDialog(page);
  await pressPrimary(page,mode==='override'||mode==='empty');
  const log=await calls(page), after=await describeDialog(page);
  const mutating=log.filter(m=>['play','usePlayer','player','save','handoff'].includes(m.op)||
    (m.op==='extras'&&m.cmd==='override'));
  if (baseline) {
    if (mode==='coreless') {
      assert.match(before.text,/Choose a core/i);
      assert.equal(plays(log).length,1,'Expected original unsafe coreless dispatch');
    } else {
      assert.equal(before.title,'Title details');
      assert.equal(after.text,before.text,'Expected original repeat of Title details');
      assert.equal(mutating.length,0);
    }
    return;
  }
  assert.equal(mutating.length,0,'No approval yet. Unexpected '+mutating.map(m=>m.op).join(', '));
  assert.notEqual(after.text,before.text,'Launch silently reopened the same title');
  assert.match(after.text,/emulator|core|RetroArch|choose program|set up/i,'Show a useful recovery step');
  assert.ok(await page.locator('.dialog button:enabled:not([data-a=back])').count(),
    'Recovery needs an actionable choice');
  assert.ok(await page.locator('.dialog :focus').count(),'Controller focus left the dialog');
  if(mode==='unassigned') {
    assert.match(after.text,/Gambatte/i,'Offer the installed candidate');
    assert.ok(after.text.includes(candidate.player.exe),'Show the program path before approval');
    await key(page,'b');
    assert.equal((await describeDialog(page)).title,before.title,'Back should return to title details');
    assert.equal(plays(await calls(page)).length,0);
  }
}
const cases=[];
const test=(name,mode,run)=>cases.push({name,mode,run});
if(!baseline){
  test('EmuDeck · keyboard link is staged and Back returns to Game folders','install',async page=>{
    await page.evaluate(()=>setupFlow.run('start'));
    const link=page.locator('[data-a=setup-deck]');
    await link.focus();await page.keyboard.press('Enter');
    await page.locator('[data-a=setup-relink]').waitFor();
    assert.equal(await page.evaluate(()=>lib.cfg.sources.length),0);
    assert.ok((await calls(page)).some(m=>m.op==='setup'&&m.cmd==='deck'&&m.expected.endsWith('roms')));
    await key(page,'b');
    assert.ok((await calls(page)).some(m=>m.op==='setup'&&m.cmd==='cancel'));
  });
  test('Setup · review, cancel a batch, retry and finish later','install',async page=>{
    await page.evaluate(()=>setupFlow.run('start'));
    for(const a of ['apps','review','careDraft'])await page.locator('[data-a=setup-'+a+']').first().click();
    const apply=page.locator('[data-a=setup-careAction][data-v=setup]');
    await apply.waitFor();
    assert.match((await describeDialog(page)).text,/438 MB/);
    assert.equal((await calls(page)).filter(m=>m.op==='emulatorCare'&&m.cmd!=='review').length,0);
    assert.ok(await apply.evaluate(b=>b===document.activeElement));
    await key(page,'down');
    assert.equal(await page.evaluate(()=>document.activeElement.dataset.a),'setup-careGroup');
    await key(page,'a');assert.equal(await apply.count(),0);
    await key(page,'a');await key(page,'up');
    assert.ok(await apply.evaluate(b=>b===document.activeElement));
    await page.evaluate(()=>window.waitCare=true);
    await key(page,'a');await page.locator('[data-emu-progress]').waitFor();
    assert.match((await describeDialog(page)).text,/25%/);
    await key(page,'b');await apply.waitFor();
    assert.ok(await apply.evaluate(b=>b===document.activeElement));
    await page.evaluate(()=>{window.waitCare=false;window.failCare=true});
    await key(page,'a');await page.locator('[role=alert]').waitFor();
    await page.evaluate(()=>window.failCare=false);
    await page.locator('[data-a=setup-careApply]').click();await apply.click();
    await page.locator('[data-a=setup-finish]').waitFor();
    assert.match((await describeDialog(page)).text,/Ready to test/);
    assert.equal(await page.evaluate(()=>Object.keys(lib.cfg.players).length),0);
    assert.ok((await calls(page)).every(m=>m.op!=='emulatorCare'||m.wizard===true));
  });
  test('Maintenance · Select, D-pad, safe cancel, toggle and focus restoration','ready',async page=>{
    await page.evaluate(()=>config('Game Boy'));
    await page.locator('[data-a=setup-careSystem]').focus();
    await key(page,'a');
    const control=page.locator('[data-a=setup-careAction][data-v=controls]');
    await control.waitFor();
    assert.ok(await control.evaluate(b=>b===document.activeElement));
    await key(page,'a');await page.locator('button[data-v=controls]:has-text("On")').waitFor();
    await key(page,'down');
    assert.ok(['update','repair'].includes(await page.evaluate(()=>document.activeElement.dataset.v)));
    const action=await page.evaluate(()=>document.activeElement.dataset.v);
    await key(page,'a');
    assert.equal(await page.evaluate(()=>document.activeElement.textContent.trim()),'Cancel');
    await page.keyboard.press('Escape');
    assert.equal(await page.evaluate(()=>document.activeElement.dataset.v),action);
    assert.equal((await calls(page)).filter(m=>m.op==='emulatorCare'&&['update','repair'].includes(m.cmd)).length,0);
    await page.locator('[data-v=reset][data-a=setup-careAction]').click();
    await page.locator('[data-a=setup-careApply]').click();
    await control.waitFor();
    await key(page,'b');
    assert.equal(await page.evaluate(()=>document.activeElement.dataset.a),'setup-careSystem');
    assert.ok((await calls(page)).some(m=>m.cmd==='reset'&&m.profile===owner));
  });
  test('Quick setup · keyboard review and return to Settings','install',async page=>{
    await page.evaluate(()=>settings('Emulators'));
    await page.locator('[data-a=setup-careAll]').focus();await page.keyboard.press('Enter');
    await page.locator('[data-a=setup-careAction]').waitFor();await page.keyboard.press('Escape');
    assert.equal(await page.evaluate(()=>document.activeElement.dataset.a),'setup-careAll');
    await page.keyboard.press('Enter');await page.locator('[data-a=setup-careAction]').waitFor();
    await page.keyboard.press('Enter');
    await page.locator('[data-a=setup-careAll]').waitFor();
    assert.ok(await page.evaluate(()=>lib.cfg.players['Game Boy']?.exe.endsWith('retroarch.exe')));
    assert.equal(plays(await calls(page)).length,0);
  });
  test('Recommended · game setup needs an explicit click and never auto-launches','install',async page=>{
    await pressPrimary(page);
    assert.match((await describeDialog(page)).text,/Recommended/);
    assert.equal((await calls(page)).filter(m=>m.op==='installPlayer').length,0);
    await page.locator('[data-a="extra-installChoice"]').click();
    await page.locator('.dialog .detail').waitFor();
    const ops=(await calls(page)).filter(m=>m.op==='installPlayer');
    assert.equal(ops.length,1);
    assert.equal(ops[0].game,id);
    assert.equal(ops[0].key,'install-key');
    assert.equal(ops[0].overrideOnly,false);
    assert.equal(plays(await calls(page)).length,0);
  });
  test('Recommended · cancel, reject, retry and display In use','install',async page=>{
    await page.setViewportSize({width:1024,height:650});
    await page.evaluate(()=>{window.waitInstall=true;config('Game Boy')});
    const button=page.locator('[data-a=installPlayer]');
    if(process.env.VIBE_PREVIEW)await page.screenshot({path:process.env.VIBE_PREVIEW});
    await button.click();
    await page.locator('[data-emu-progress]').waitFor();
    assert.equal(await page.locator('.dialog progress').getAttribute('value'),'0.42');
    await key(page,'b');
    await button.waitFor();
    await page.evaluate(()=>{window.waitInstall=false;window.denyInstall=true});
    await button.click();
    assert.match((await describeDialog(page)).text,/SHA-256/);
    await key(page,'b');
    await page.evaluate(()=>window.denyInstall=false);
    await button.click();
    await page.locator('.emu-choice .tag').waitFor();
    assert.equal(await button.count(),0);
    assert.equal(plays(await calls(page)).length,0);
  });
  test('Recommended · setup changes the draft only','install',async page=>{
    await page.evaluate(()=>setupFlow.run('start'));
    for(const a of ['apps','review','pick','install'])await page.locator('[data-a=setup-'+a+']').first().click();
    await page.locator('[data-a=setup-finish]').waitFor();
    const messages=(await calls(page)).filter(m=>m.op==='setup'&&m.cmd==='install');
    assert.equal(messages.length,1);
    assert.equal(messages[0].system,platform);
    assert.equal(await page.evaluate(()=>Object.keys(lib.cfg.players).length),0);
  });
}
for(const mode of ['unassigned','empty','stale','override','coreless'])
  test((baseline?'reproduce 2.10.1 · ':'recover safely · ')+mode,mode,page=>checkBlocked(page,mode));
test('offline file offers a rescan','offline',async page=>{
  assert.equal((await describeDialog(page)).action,'scan');
  assert.equal(plays(await calls(page)).length,0);
});
test('Launch check · inspect both paths, explicitly select, then play','unassigned',async page=>{
  await page.locator('.dialog [data-a="extra-health"]').click();
  const option=page.locator('[data-a="extra-override"][data-v="'+candidate.key+'"]');
  const label=await option.innerText();
  assert.ok(label.includes(candidate.player.exe)&&label.includes('gambatte_libretro.dll'));
  assert.equal((await calls(page)).some(m=>['extras','play','usePlayer'].includes(m.op)),false);
  await option.click();
  const selected=(await calls(page)).filter(m=>m.op==='extras'&&m.cmd==='override');
  assert.equal(selected.length,1);
  assert.equal(selected[0].profile,owner);
  assert.equal(selected[0].key,candidate.key);
  assert.equal(selected[0].game,id);
  assert.equal(plays(await calls(page)).length,0);
  await page.locator('.dialog [data-a="extra-test"]').click();
  const play=plays(await calls(page));
  assert.equal(play.length,1);
  assert.equal(play[0].owner,owner);
});
test('Title details · initial controller focus','unassigned',async page=>{
  const before=await describeDialog(page);
  if(baseline) assert.equal(before.focus,'gameTab','Expected Overview to take focus in 2.10.1');
  else assert.equal(before.focus,before.action,'Focus should start on the primary action');
});
test('approved emulator · one owner-scoped play request','ready',async page=>{
  await pressPrimary(page,true);
  const log=await calls(page),play=plays(log);
  assert.equal(play.length,1);
  assert.equal(play[0].game,id);
  assert.equal(play[0].owner,owner);
  assert.equal(play[0].profile,owner);
  assert.equal(play[0].resume,false);
  if(!baseline)assert.equal(play[0].emulatorUpscaling,true);
  assert.ok(log.findIndex(m=>m.op==='resumeMeta')>=0&&log.findIndex(m=>m.op==='resumeMeta')<log.indexOf(play[0]));
});
if(!baseline)test('Emulator upscaling · controller, persistence, player isolation and launch','ready',async page=>{
  await key(page,'b');
  await page.locator('header [data-a="settings"]').click();
  await page.locator('.dialog [data-a="settings"][data-v="Emulators"]').click();
  const toggle=page.getByRole('switch',{name:'Emulator upscaling'});
  assert.equal(await toggle.getAttribute('aria-checked'),'true');
  if(process.env.VIBE_UPSCALING_CAPTURE){
    await page.evaluate(()=>document.fonts.ready);
    await page.waitForTimeout(300);
    await page.screenshot({path:process.env.VIBE_UPSCALING_CAPTURE});
  }
  await toggle.focus();
  await key(page,'a');
  assert.equal(await toggle.getAttribute('aria-checked'),'false');
  assert.ok(await toggle.evaluate(el=>el===document.activeElement));
  const saved=(await calls(page)).filter(m=>m.op==='save').at(-1).v;
  assert.equal(saved.id,owner);
  assert.equal(saved.emulatorUpscaling,false);
  await page.evaluate(profile=>{
    close();
    useDb({current:profile.id,players:[profile]});
    settings('Emulators');
  },saved);
  assert.equal(await toggle.getAttribute('aria-checked'),'false');
  await key(page,'b');
  await page.evaluate(id=>act('play',id),id);
  await page.waitForFunction(()=>testCalls.some(m=>m.op==='play'));
  const play=plays(await calls(page)).at(-1);
  assert.equal(play.emulatorUpscaling,false);
  assert.equal(play.retroFullscreen,true);
  await page.evaluate(()=>{
    window.profileScope='other';
    useDb({current:'other',players:[{id:'other',name:'Other player'}]});
    settings('Emulators');
  });
  assert.equal(await toggle.getAttribute('aria-checked'),'true');
  await toggle.click();
  await toggle.click();
  assert.equal(await toggle.getAttribute('aria-checked'),'true');
});
test('private checkpoint · require a choice before loading','checkpoint',async page=>{
  await pressPrimary(page);
  assert.equal(plays(await calls(page)).length,0);
  await page.locator('[data-a="extra-loadMine"]').click();
  const play=plays(await calls(page));
  assert.equal(play.length,1);
  assert.equal(play[0].resume,true);
  if(!baseline)assert.equal(play[0].emulatorUpscaling,true);
});
test('Hardcore · do not request managed checkpoints','hardcore',async page=>{
  await pressPrimary(page);
  const log=await calls(page);
  assert.equal(log.some(a=>a.op==='resumeMeta'),false);
  assert.equal(plays(log).length,1);
  assert.equal(plays(log)[0].autoState,false);
});
test('Guide · pin, swap twice, change corner and size, hide, show, switch controls and end','guide',async page=>{
  const click=async a=>page.locator('button[data-action="'+a+'"]').first().click();
  // The Windows Guide starts on Return to Hub when a game is running.
  assert.equal(await page.evaluate(()=>document.activeElement.dataset.action),baseline||linux?'pinVideo':'home');
  await page.locator('button[data-action="pinVideo"]').focus();
  await key(page,'a');
  await click('swap'); await click('swap'); await click('corner:2'); await click('size');
  await click('hide'); await click('hide'); await click('video'); await click('game');
  await click('more'); await click('release');
  const actions=(await calls(page)).filter(m=>m.op==='guideAction');
  assert.deepEqual(actions.map(m=>[m.action,m.key,m.value]),[
    ['layout','video',0],['layout','game',0],['layout','video',0],['corner','',2],
    ['size','',2],['layout','hidden',0],['layout','video',0],['focus','video',0],
    ['focus','game',0],['release','',0]
  ]);
  assert.equal(actions[0].play,true);
});
test('Guide · Back cancels close and returns focus without saving or closing','guide',async page=>{
  await page.locator('button[data-action="askGame"]').click();
  assert.equal(await page.evaluate(()=>document.activeElement.dataset.action),'back');
  await key(page,'b');
  assert.equal(await page.evaluate(()=>document.activeElement.dataset.action),'askGame');
  assert.equal((await calls(page)).filter(m=>m.op==='guideAction').length,0);
});
if(!baseline&&!linux&&!/^2\.10\.[12](?:\s|$)/.test(version)) {
  test('Video first · Media controls to Library to Play with one stream','watch',async page=>{
    await page.locator('[data-a="nav"][data-v="Media"]').first().click();
    await page.locator('[data-a="media-open"][data-v="media-demo"]').first().click();
    await page.evaluate(()=>window.receive({mediaEvent:'menu',host:'video.example.invalid'}));
    await page.locator('.dialog [data-a="media-games"]').focus();
    await key(page,'a');
    await page.locator('main [data-a="media-command"][data-v="resume"]').waitFor();
    await page.locator('main [data-a="game"][data-v="fixture-01"]').first().click();
    const log=await calls(page);
    assert.equal(log.filter(m=>m.op==='openMedia').length,1);
    assert.equal(log.filter(m=>m.op==='mediaCommand').length,0);
    assert.equal(plays(log).length,1);
    assert.equal(plays(log)[0].owner,owner);
    await page.evaluate(()=>window.receive({mediaEvent:'closed'}));
    assert.equal(await page.locator('main [data-a="media-command"][data-v="resume"]').count(),0);
  });
  test('Guide · playing video offers the game library without releasing the stream','videoGuide',async page=>{
    await page.locator('[data-action="games"]').click();
    assert.deepEqual((await calls(page)).filter(m=>m.op==='guideAction').map(m=>m.action),['games']);
  });
}
async function main() {
  if(baseline) assert.equal(version,'2.10.1','Baseline mode is only for 2.10.1');
  console.log('VibeHub '+version+' · '+(baseline?'defect reproduction':'repair checks')+' · simulated bridge');
  const browser=await chromium.launch({headless:true,executablePath:browserPath,
    args:['--disable-background-networking','--disable-extensions','--no-first-run']});
  let passed=0;
  try {
    const context=await browser.newContext({serviceWorkers:'block',acceptDownloads:false,
      viewport:{width:1449,height:1065}});
    await context.route('**/*',route=>{
      const u=new URL(route.request().url());
      if(u.origin!==origin||!files.has(u.pathname))return route.abort();
      return route.fulfill({body:files.get(u.pathname),contentType:types[u.pathname.split('.').pop()]});
    });
    for (const {name,mode,run} of cases) {
      let fixture;
      try {
        fixture=await openFixture(context,mode);
        await run(fixture.page);
        assert.deepEqual(fixture.errors,[]);
        console.log('PASS '+name);passed++;
      } catch(e) {
        console.error('FAIL '+name+' — '+e.message);
        process.exitCode=1;
      } finally {
        for (const p of context.pages()) await p.close();
      }
    }
  } finally {await browser.close()}
  console.log(passed+'/'+cases.length+' checks passed');
}
main().catch(e=>{console.error(e.message);process.exitCode=1});
