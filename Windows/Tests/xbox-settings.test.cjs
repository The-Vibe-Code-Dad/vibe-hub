// Exercise the shipped menu code without opening windows or changing Windows.
const fs=require('node:fs'),path=require('node:path'),vm=require('node:vm'),assert=require('node:assert/strict');
const src=name=>fs.readFileSync(path.join(__dirname,'..','ui',name),'utf8');
const state={gameBar:'off',guideLogo:true},elements=new Map();
function $(id){
 if(!elements.has(id)){
  const classes=new Set();
  elements.set(id,{id,isConnected:true,textContent:'',nextSibling:{textContent:''},classList:{contains:c=>classes.has(c),toggle(c,on=!classes.has(c)){if(on)classes.add(c);else classes.delete(c);return on}},
   insertAdjacentHTML(where,content){this.html=content},closest(){return this},setAttribute(k,v){this[k]=String(v)}});
 }
 return elements.get(id);
}
const api=async(op,d)=>{
 if(op==='init')return {settings:{guideLogo:state.guideLogo},guideKey:true,gameBar:state.gameBar,pauseGames:true};
 if(op==='pauseGamesState')return true;
 if(op==='guideLogo')return state.guideLogo=d.enabled;
 if(op==='gameBar')return state.gameBar=d.mode;
 if(op==='xboxButton'){
  assert.ok(['guideLogo','gameBar'].includes(d.target));
  state[d.target]=d.target==='guideLogo'?d.enabled:d.enabled?'on':'off';
 }else assert.equal(op,'buttons');
 return {...state};
};
const win={xboxButtons:{...state},addEventListener(k,fn){this[k]=fn}};
const env=vm.createContext({window:win,api,$,dialog:{querySelector:$},data:(a,v)=>'data-a="'+a+'" data-v="'+v+'"',modal:'settings',settingsTab:'System',toast:()=>{},tell:(id,value)=>{$(id).textContent=value},esc:String,padGuide:{label:String}});
const hub=src('hub.js'),pad=src('pad.js');
vm.runInContext(src('controller-settings.js'),env);
const prefs=vm.runInContext('buttonPrefs',env);
const check=(key,value)=>{
 const b=$('[data-a="xboxButton"][data-v="'+key+'"]');
 assert.equal(b['aria-checked'],String(value));assert.equal(b.classList.contains('on'),value);
};
(async()=>{
 assert.match(hub,/case 'xboxButton':\s*return buttonPrefs.sync\(v\)/);
 const rows=prefs.rows((t,d,a)=>a);
 assert.equal((rows.match(/role="switch"/g)||[]).length,2);
 assert.match(rows,/Xbox button opens Vibe Guide/);assert.match(rows,/Xbox button opens Game Bar/);
 prefs.paint();check('guideLogo',true);check('gameBar',false);
 await prefs.sync('guideLogo');check('guideLogo',false);check('gameBar',false);
 // Settings can repaint an existing report. Start this isolated menu with no device report.
 const paint=pad.indexOf('function paintStatus()');
 assert.ok(paint>0);
 await vm.runInContext('let lastStatus=null, liveDeadZone=0.21;\n'+pad.slice(paint),env);
 assert.equal($('#logoToggle')['aria-checked'],'false');
 await $('#barSwitch').onclick();await win.focus();check('gameBar',true);check('guideLogo',false);
 await prefs.sync('gameBar');await prefs.sync('guideLogo');await win.onfocus();
 assert.equal($('#barSwitch')['aria-checked'],'false');assert.equal($('#logoToggle')['aria-checked'],'true');
 await $('#logoToggle').onclick();await win.focus();check('guideLogo',false);check('gameBar',false);
 state.gameBar='unknown';await win.focus();assert.equal($('[data-a="xboxButton"][data-v="gameBar"]').disabled,true);
 console.log('PASS · System and Pad switches update independently and refresh on focus');
})().catch(err=>{console.error(err);process.exitCode=1});
