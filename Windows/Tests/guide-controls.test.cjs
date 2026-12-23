// Read-only UI checks. No game or browser is launched.
const fs=require('node:fs'),path=require('node:path'),vm=require('node:vm'),assert=require('node:assert/strict');
const src=name=>fs.readFileSync(path.join(__dirname,'..','ui',name),'utf8');
const elements=new Map();
function $(selector){
 if(!elements.has(selector))elements.set(selector,{dataset:{},style:{setProperty(k,v){this[k]=v},removeProperty(k){delete this[k]}},setAttribute(k,v){this[k]=v},focus(){},scrollIntoView(){}});
 return elements.get(selector);
}
const state={active:false,target:'Game',pauseGames:true,guideLogo:true,gameBar:'off',power:'62%',family:'xbox',display:'TV',picture:'none',size:1,corner:0,audio:{game:{},media:{},discord:{}}};
const calls=[];
const ctx=vm.createContext({window:{},document:{addEventListener(){},activeElement:$('active')},$, $$:()=>[],padGuide:{set(){}},esc:String,icon:()=>'',ctrl:()=>'',toast(message){throw Error(message)},api:async(op,d)=>{
 if(op==='init')return {...state};
 assert.equal(op,'guideAction');
 calls.push(d);
 if(d.action==='stickShortcuts')state.stickShortcuts=d.key==='on';
 if(d.action==='pauseGames')state.pauseGames=d.key==='on';
 if(d.action==='gameBar')state.gameBar=d.key;
 if(d.action==='guideLogo')state.guideLogo=d.key==='on';
 return {...state};
}});
assert.ok(src('guide.html').includes('id="padPower"'));
const shared=src('system.js');
vm.runInContext(shared.slice(shared.indexOf('function bindBackNavigation('),shared.indexOf('const brand')),ctx);
vm.runInContext(src('guide.js'),ctx);
const choose=a=>vm.runInContext('act('+JSON.stringify(a)+')',ctx);
const draw=(power,opened=false)=>ctx.window.receive({state:{...state,power},opened});
(async()=>{
 await Promise.resolve();
 const p=$('#padPower'),main=$('main');
 assert.equal(p.title,'Controller battery · 62%');
 assert.match($('footer').innerHTML,/Return to Game/);
 const initial=main.innerHTML;
 for(const [level,label,band] of [['20%','20%','Low'],['10%','10%','Empty'],['0%','0%','Empty'],['Full','Full','Full'],['USB','Wired','USB'],['Empty','Critical','Empty'],['Unknown','Unknown','Unknown']]){
  draw(level);assert.equal(p.dataset.level,band);assert.equal(p.title,'Controller battery · '+label);
  assert.equal(main.innerHTML,initial);
 }
 draw('');assert.ok(p.hidden);
 draw('9%<script>');assert.ok(p.hidden);
 draw('62%');assert.ok(!p.hidden);
 await choose('pauseOptions');await choose('pauseGames:off');assert.equal(state.pauseGames,false);
 assert.match(main.innerHTML,/Automatic pause<span>Off/);
 state.active=true;draw('62%',true);
 assert.match($('footer').innerHTML,/Return to Game/);
 for(const label of ['Preferred corner','Audio outputs','More','Discord'])assert.ok(main.innerHTML.includes(label));
 await choose('more');assert.match(main.innerHTML,/Pause game in Guide/);
 await choose('pauseOptions');await choose('pauseGames:on');assert.equal(state.pauseGames,true);
 await choose('back');await choose('more');await choose('xboxOptions');await choose('gameBar:off');assert.equal(state.gameBar,'off');
 await choose('guideLogo:off');assert.equal(state.guideLogo,false);
 assert.match(main.innerHTML,/Open Vibe Guide<span>Off/);
 await choose('gameBar:on');assert.equal(state.gameBar,'on');assert.equal(state.guideLogo,false);
 await choose('gameBar:off');await choose('guideLogo:on');assert.equal(state.gameBar,'off');assert.equal(state.guideLogo,true);
 assert.match(src('pad.js'),/batteryAlerts:\s*true/);
 state.game='window-token';state.gameName='Game';draw('62%',true);
 assert.ok(main.innerHTML.indexOf('Quit game & return to Hub')<main.innerHTML.indexOf('Picture in picture'));
 await choose('home');assert.equal(calls.at(-1).action,'home');
 const prev=calls.length;await choose('askGame');assert.equal(calls.length,prev);
 assert.match(main.innerHTML,/I saved · Quit & return to Hub/);
 state.game='changed';draw('60%');await choose('closeGame');assert.equal(calls.at(-1).key,'window-token');
 state.checkpoint=true;draw('60%',true);assert.match(main.innerHTML,/Save & return to Hub/);
 await choose('askGame');assert.doesNotMatch(main.innerHTML,/Quit without a checkpoint/);
 state.dolphin=true;draw('60%',true);await choose('askGame');
 assert.match(main.innerHTML,/Quit without a checkpoint/);
 const manual=calls.length;await choose('askDolphinQuit');
 assert.match(main.innerHTML,/I saved in-game · Quit Dolphin/);
 await choose('back');assert.equal(calls.length,manual);
 await choose('askGame');await choose('askDolphinQuit');await choose('closeGame');
 assert.equal(calls.at(-1).action,'closeGame');assert.equal(calls.at(-1).key,state.game);
 state.dolphin=false;
 state.checkpoint=false;state.video='video';state.videoName='Plex';state.picture='video';state.trayHidden=false;state.stickShortcuts=false;draw('60%',true);
 assert.match(main.innerHTML,/Hide Hub in tray/);
 await choose('trayHub');assert.equal(calls.at(-1).action,'trayHub');
 state.trayHidden=true;state.managed=true;state.canSeek=true;draw('60%',true);
 assert.doesNotMatch(main.innerHTML,/Hide Hub in tray/);
 await choose('videoOptions');assert.match(main.innerHTML,/Play \/ pause/);
 await choose('seek:back');assert.equal(calls.at(-1).action,'seek');assert.equal(calls.at(-1).key,'back');
 await choose('togglePlayback');assert.equal(calls.at(-1).action,'togglePlayback');
 await choose('back');await choose('more');assert.match(main.innerHTML,/Off · Use the Guide/);
 await choose('stickShortcuts');assert.equal(state.stickShortcuts,true);
 await choose('stickShortcuts');assert.equal(state.stickShortcuts,false);
 await choose('back');state.trayHidden=false;state.canSeek=false;state.managed=false;
 console.log('PASS · Hide Hub in tray, Plex Guide transport and optional right-stick shortcuts');
 state.pauseGames=false;draw('60%',true);
 assert.match(main.innerHTML,/pause in-game/);
 Object.assign(state,{emulatorPause:true,gamePaused:true,pauseGames:true,pauseForVideo:true});
 draw('60%',true);
 assert.match(main.innerHTML,/emulator stays paused while you control Plex/);
 assert.match($('footer').innerHTML,/Emulator paused/);
 state.emulatorPause=false;state.gamePaused=false;
 for(const corner of ['game','video']){
  for(const control of ['game','video']){
   state.picture=corner;state.control=control;draw('60%',true);
   const html=main.innerHTML;
   assert.match(html,/pause in-game/);
   for(const index of [0,1,2,3]){
    const start=calls.length;
    await choose('corner:'+index);await choose('size');
    assert.deepEqual(calls.slice(start).map(c=>c.action),['corner','size']);
    assert.equal(calls[start].value,index);
    assert.ok(main.innerHTML.split('data-action="'+control+'"')[1].split('</button>')[0].includes('aria-pressed="true"'));
   }
   assert.ok(html.indexOf('Control game')<html.indexOf('Swap views')&&html.indexOf('Control Plex')<html.indexOf('Swap views'));
   for(const role of ['game','video']){
    const b=html.split('data-action="'+role+'"')[1].split('</button>')[0];
    assert.ok(b.includes('aria-pressed="'+(control===role)+'"'));
    assert.ok(b.includes('<small>'+(role===corner?'Corner':'Main screen')+'</small>'));
    await choose(role);
    const request=calls.at(-1);
    assert.equal(request.action,'focus');assert.equal(request.key,role);assert.equal(request.source,state[role]);
   }
   await choose('swap');
   assert.equal(calls.at(-1).action,'layout');assert.equal(calls.at(-1).key,corner==='game'?'video':'game');
  }
 }
 console.log('PASS · explicit controller target with either game or player in the corner');
 for(const mode of ['game','video','chat','music','voice']){
  state.picture='hidden';state.showMode=mode;draw('60%',true);
  await choose('hide');
  assert.equal(calls.at(-1).action,'layout');assert.equal(calls.at(-1).key,mode);
 }
 state.picture='game';draw('60%',true);
 Object.assign(state,{managed:true,tracked:true,grayjayState:'playing'});draw('60%',true);
 assert.match(main.innerHTML,/aria-label="Pause video"/);
 state.grayjayState='paused';draw('60%',true);
 assert.match(main.innerHTML,/aria-label="Play video"/);
 state.grayjayState='unknown';draw('60%',true);
 assert.match(main.innerHTML,/data-action="togglePlayback"[^>]+disabled/);
 delete state.grayjayState;draw('60%',true);
 console.log('PASS · Guide Show follows the last layout reported by Hub across input methods');
 await choose('askGame');assert.match(main.innerHTML,/Keep the video open/);
 console.log('PASS · separate return and quit, original window identity, snapshot and paired playback');
 console.log('PASS · live levels, disconnect, accessibility text, pause controls, Game Bar, picture and sound controls');
})().catch(e=>{console.error(e);process.exitCode=1});
