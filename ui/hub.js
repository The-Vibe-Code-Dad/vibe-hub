const colors=['#ffa870','#76ead3','#8bc4ff','#c3a0ff','#ffa6c2','#f5db77','#99de97','#f98176'];
const covers=[['#22669b','#10243d'],['#7a62b7','#352359'],['#307d88','#163848'],['#5c73d9','#374785'],['#5f6d81','#222d40'],['#30a1e2','#174a80'],['#cc7169','#572e5b'],['#37a78b','#175465']];
const tabs=[['Home','house'],['Library','library'],['Collections','layers'],['Activity','chart-no-axes-column']];
const $main=$('main'),overlay=$('#overlay'),dialog=$('.dialog'),uid=()=>crypto.randomUUID();
const player=(name='Player 1',color=colors[0])=>({name,id:uid(),color,fav:[],dock:[],hidden:[],folders:[],orders:{},log:[],meta:{},layout:'Grid',cols:6,rows:3,sort:'Default',wall:'',music:'',sfx:false,menu:'VibeHub'});
let lastPlatform='',fromHome=false;
let db,P,lib,G,byID,appStart,padStart=false,launchFull=true,full,tab='Home',filter='All',folder='',query='',page=0,selected=new Set(),bulk=false,active={},modal='',prev,focusId='',settingsTab='Appearance',drag='',lastStatus={},profileColor,context='',stepBack=null,gameTab='Overview',editing='',lastPad=false,audioCtx;
const q=esc,nm=g=>P.meta[g.id]?.name||g.name,shown=()=>G.filter(g=>!P.hidden.includes(g.id)),sortedLog=()=>[...P.log].sort((a,b)=>b.begin-a.begin),recent=()=>[...new Set(sortedLog().map(x=>x.id))].map(id=>byID[id]).filter(g=>g&&!P.hidden.includes(g.id));
const time=s=>!Number.isFinite(s)?"0s":s>=3600?Math.floor(s/3600)+'h '+Math.floor(s%3600/60)+'m':s>=60?Math.floor(s/60)+'m '+s%60+'s':s+'s';
const sum=a=>a.reduce((n,e)=>n+e.seconds,0);
const date=t=>new Date(t).toLocaleDateString(undefined,{month:'short',day:'numeric'}),today=()=>new Date().toLocaleDateString(undefined,{weekday:'long',month:'long',day:'numeric'});
const img=x=>/^\/media\/[a-z0-9.]+$/i.test(x||'')?'https://assets.vibe.local'+x:'';
const col=x=>colors.includes(x)?x:colors[0],flip=(a,k)=>a.includes(k)?a.splice(a.indexOf(k),1):a.push(k);
const data=(a,v='')=>`data-a="${a}" data-v="${q(v)}"`;
const btn=(a,v,ic,txt='',cl='',title='')=>`<button ${data(a,v)} class="${cl} ${txt?'':'square'}" ${title?`aria-label="${q(title)}" title="${q(title)}"`:''}>${ic?icon(ic,20):''}${q(txt)}</button>`;
const option=(a,v,ic,title,sub='',on=false)=>`<button ${data(a,v)} class="opt ${on?'active':''}">${icon(ic,22)}<div class="grow">${q(title)}${sub?`<small>${q(sub)}</small>`:''}</div></button>`;
const select=(id,items,value)=>`<select id="${id}" aria-label="${id}">${items.map(x=>`<option ${x==value?'selected':''} value="${q(x)}">${q(x)}</option>`).join('')}</select>`;
const sect=(title,tail='')=>`<div class="section row between"><h2>${q(title)}</h2>${tail}</div>`;
const empty=(ic,t,body='',action='')=>`<div class="empty">${icon(ic,40)}<h2>${q(t)}</h2><p>${q(body)}</p>${action}</div>`;
const avatar=p=>`<div class="avatar" style="--col:${col(p.color)}">${q(p.name.trim().split(/\s+/).map(x=>x[0]).join('').slice(0,2).toUpperCase())}</div>`;
function setLib(v){lib={suggestions:{},review:{},counts:{},...v};G=lib.games;byID=Object.fromEntries(G.map(g=>[g.id,g]))}
const save=()=>api('save',{v:db});
function useDb(raw){
 db=raw?.players?.length?raw:{players:[player()],current:''};
 db.players=db.players.map(x=>({...player(),...x}));P=db.players.find(x=>x.id==db.current)||db.players[0];db.current=P.id;
 checkpoints={};refreshResume();save();music(false)
}
function status(d=lastStatus){lastStatus=d;padGuide.set(d.family);if(!$('#status'))return;
 $('#status').innerHTML=`<span class="row ${d.connected?'online':''}" title="${q([d.connected?padGuide.title():'Disconnected',d.device,d.charge].filter(Boolean).join(' · '))}">${icon('gamepad-2',22)}${d.connected?'<i class="dot"></i>':''}</span>${icon(d.network?'wifi':'wifi-off',18)}${d.pc>=0?d.pc+'%':''}<b id="clock">${new Date().toLocaleTimeString([],{hour:'numeric',minute:'2-digit'})}</b>`}
function chromeUI(){
 document.documentElement.style.setProperty('--ac',col(P.color));
 document.documentElement.style.setProperty('--cols',displayTools.columns());
 $('header').innerHTML=brand('Hub')+`<nav>${tabs.map(([t,ic])=>btn('nav',t,ic,t,t==tab?'active':'')).join('')}</nav><div class="grow"></div><div class="row tools">${btn('search','','search','','ghost','Search')+btn('settings','','settings-2','','ghost','Settings')+btn('quick','','panels-top-left','','ghost','Quick panel')}<button class="profile" ${data('profiles')}>${avatar(P)}<span>${q(P.name)}</span>${icon('chevron-down',16)}</button></div>`;
 $('footer').innerHTML=`<div class="row">${ctrl('A',bulk?'Select':'Open')+ctrl('B','Back')+ctrl('X','Favorite')+ctrl('Y','Details')+ctrl('LB  RB','Tabs')}</div><div class="row"><div class="row connection" id="status"></div>${btn('full','',full?'minimize':'maximize','','','Full screen · F11')+btn('min','','minus','','','Minimize')+btn('close','','x','','','Close Hub')}</div></div>`;status()
}
function cover(g){
 const m=P.meta[g.id]||{},art=img(m.art)||img(g.art),logo=img(g.logo),i=G.indexOf(g),c=covers[Math.max(0,i)%covers.length];
 return `<div class="cover" style="--c1:${c[0]};--c2:${c[1]}"><div class="pattern"></div>${art?`<img loading="lazy" class="art" src="${art}">`:logo?`<img class="logo" src="${logo}">`:`<div class="monogram">${q(nm(g).split(/\s+/).filter(x=>/[a-z0-9]/i.test(x)).slice(0,2).map(x=>x[0]).join('').toUpperCase())}</div>`}${!g.online?`<div class="badge">${icon('hard-drive',14)}Offline</div>`:active[g.id]?'<div class="badge">Running</div>':''}${P.fav.includes(g.id)?`<div class="badge fav">${icon('star',15)}</div>`:''}</div>`
}
const tile=(g,compact=false)=>`<button class="tile ${selected.has(g.id)?'chosen':''}" ${data('game',g.id)} title="${q(displayTools.label(g))} · ${padGuide.label('Y')} or right-click for details" draggable="true">${cover(g)}${displayTools.badge(g)}<b>${q(displayTools.label(g))}</b>${compact?'':`<small>${q(g.platform)}</small>`}</button>`;
const platforms=()=>[...new Set(shown().map(g=>g.platform))].sort((a,b)=>Number(['Apps','Emulators'].includes(a))-Number(['Apps','Emulators'].includes(b))||a.localeCompare(b));
function systemTile(name,i,items,custom=''){
 items=displayTools.group(items);
 const ic=custom?'folder':name=='Apps'?'layout-grid':name=='Emulators'?'cpu':/Game Boy|PSP|DS/.test(name)?'smartphone':name=='GameCube'?'box':name=='PlayStation'?'disc-3':name=='Switch'?'columns-2':name=='PC'?'monitor':'gamepad-2';
 return `<button class="system" ${data(custom?'folder':'filter',custom||name)}><div class="symbol" style="--col:${colors[(i+1)%colors.length]}">${icon(ic,25)}</div><div class="grow"><b class="ell">${q(name)}</b><small>${items.length} ${items.length==1?'item':'items'}${items.length&&items.every(g=>!g.online)?' · offline':''}</small></div></button>`
}
const marks={"Game Boy":"gb","Game Boy Color":"gbc","Game Boy Advance":"gba","GameCube":"gc","Nintendo 64":"n64","PlayStation":"psx","Switch":"switch","Wii":"wii","Wii U":"wiiu","NES":"nes","SNES":"snes","Nintendo DS":"nds","Nintendo 3DS":"n3ds","PlayStation 2":"ps2","PlayStation 3":"ps3","PlayStation 4":"ps4","PlayStation 5":"ps5","Xbox Series X|S":"series","Xbox One":"xboxone","PSP":"psp","Genesis":"genesis","Master System":"mastersystem","Game Gear":"gamegear","Dreamcast":"dreamcast","Saturn":"saturn","Arcade":"arcade","Neo Geo":"neogeo","Xbox":"xbox","Xbox 360":"xbox360","Atari 2600":"atari2600","Atari 7800":"atari7800","PC Engine":"pcengine","Virtual Boy":"virtualboy","Amiga":"amiga","DOS":"dos","PS Vita":"psvita","32X":"sega32x","Sega CD":"segacd","Neo Geo Pocket":"ngp","WonderSwan":"wonderswan","Atari Jaguar":"atarijaguar","Atari Lynx":"atarilynx","Atari 5200":"atari5200","ColecoVision":"colecovision","Intellivision":"intellivision","Channel F":"channelf","Commodore 64":"c64","ZX Spectrum":"zxspectrum","PC":"pc","Steam":"steam"};
const consoleColors={series:'#167e42',xboxone:'#126b31',ps4:'#155bb2',ps5:'#2358ab',gb:'#157b79',gc:'#6057bd',n64:'#3076a0',psx:'#3c59b5',switch:'#c03142',xbox:'#2e854d',xbox360:'#2e854d',ps2:'#2e53aa',ps3:'#3851a2',steam:'#2479b6',wii:'#48a7c4',psp:'#41509d',gba:'#5b59b1'};
function platformTile(name,i,items){
 items=displayTools.group(items);
 const key=marks[name],n=items.length,available=items.filter(g=>g.online).length;
 const caption=n+(n==1?' game':' games')+(available==0?' · Offline':available==n?'':' · '+available+' available');
 let art=key?`<span class="machine"><img draggable="false" src="platforms/${key}.${['ps5','series','xboxone'].includes(key)?'art.svg':'webp'}" alt=""></span><img draggable="false" class="wordmark" src="platforms/${key}.svg" alt="${q(name)}">`:`<strong>${q(name)}</strong>`;
 let tint=consoleColors[key]||colors[(i+2)%colors.length];
 return `<button class="platform" ${data('platform',name)} aria-label="${q(name)} · ${q(caption)}" style="--tonal:${tint}"><span class="face">${art}</span><small>${q(caption)}</small></button>`
}

const menuStyles=['VibeHub','PS3 · Crossbar','Xbox · Original','Xbox 360 · Blades'],modes=['cross','orb','blades'];
const classicMode=()=>modes[menuStyles.indexOf(P.menu)-1];
let classicGroup=0,classicIndex=0,classicCount=1;
function classicMove(k){
 if(k=='left'||k=='right'){classicGroup=(classicGroup+(k=='right'?1:3))%4;classicIndex=0}
 else classicIndex=(classicIndex+(k=='down'?1:classicCount-1))%classicCount;
 render(true)
}
function classicHome(games,systems){
 const mode=classicMode();
 let groups=[
 ['Quick launch','rocket','#ee8421',[...games.map(g=>['game',g.id,displayTools.label(g),displayTools.caption(g),'play',g]),['addLauncher','','Add launcher','Windows app or shortcut','plus'],['filter','Ready','View all','Available now','library']]],
 ['Platforms','gamepad-2','#55971e',[...systems.map(x=>['platform',x,x,(n=>n+(n==1?' title':' titles'))(shown().filter(g=>g.platform==x).length),'gamepad-2']),['addmenu','','Add games','Find games on your PC','folder-plus']]],
 ['Library','layers','#196bba',[['nav','Library','All games','Browse your games and apps','library'],['filter','Favorites','Favorites','Your starred games','star'],['filter','Recent','Recently played','Jump back in','history'],['nav','Collections','Collections','Your folders','layers'],['search','','Search','Find a title','search']]],
 ['System','settings-2','#7452a1',[['settings','Appearance','Appearance','Home menu and background','palette'],['profiles','','Switch player',P.name,'users'],['settings','Library','Game folders','Manage files and launchers','folder-search'],['settings','Emulators','Emulators','Programs and cores','cpu'],['settings','System','Startup & display','Full screen and sign-in','monitor'],['pad','','Vibe Pad','Controller settings','gamepad-2'],['close','','Exit VibeHub','Return to desktop','power']]]
 ];
 const [label,ic,color,entries]=groups[classicGroup];classicCount=entries.length;classicIndex=Math.min(classicIndex,classicCount-1);
 const tabs=groups.map(([title,i,c],j)=>`<button ${data('classicGroup',j)} class="rail ${j==classicGroup?'here':''}" style="--tab:${c}">${icon(i,40)}<span>${q(title)}</span></button>`);
 const list=entries.map(([a,v,t,sub,i,g],j)=>`<button ${data(a,v)} class="pick ${j==classicIndex?'current':''}" data-index="${j}">${g?cover(g):a=='platform'&&marks[v]?`<img class="pmark" src="platforms/${marks[v]}.svg">`:icon(i,30)}<span><b class="ell">${q(t)}</b><small class="ell">${q(sub)}</small></span></button>`).join('');
 const count=`<span class="counter">${String(classicIndex+1).padStart(2,'0')} &nbsp; / &nbsp; ${String(classicCount).padStart(2,'0')}</span>`;
 const tray=`<div class="picklist">${list}</div>`;
 const beam=`<svg class="beam" viewBox="0 0 1600 600" preserveAspectRatio="none">${Array.from({length:28},(_,n)=>`<path d="M-5 ${330+n*2} C460 ${40+n},940 ${580-n*5},1610 ${105+n*6}" fill="none" stroke="white" opacity="${.025+n/500}"/>`).join('')}</svg>`;
 let body=mode=='cross'?beam+`<div class="railrow">${tabs.join('')}</div>${tray}${count}`:
 mode=='orb'?`<div class="reactor"><div class="core">${icon(ic,75)}</div></div><div class="railrow">${tabs.join('')}</div><section><h2>${q(label)} ${count}</h2>${tray}</section>`:
 `${tabs.slice(0,classicGroup).join('')}<section><h2>${icon(ic,37)}${q(label)} ${count}</h2>${tray}<aside>${icon(ic,134)}<b>${q(entries[classicIndex][2])}</b><span>${q(entries[classicIndex][3])}</span></aside></section>${tabs.slice(classicGroup+1).join('')}`;
 return `<div class="classic ${mode}" style="--blade:${color}">${body}</div>`
}

let checkpoints={},resumeRequest=0,resumeFocus=false;
const isLive=g=>active[g.id]?.owner===P.id&&!active[g.id].detached;
const touched=s=>s.last??(s.seconds>0?s.begin:0);
function resumeGames(){
 const rows=[],seen=new Set();
 for(const s of [...P.log].sort((a,b)=>touched(b)-touched(a))){
  const g=byID[s.id];
  if(!g||g.kind=='app'||!touched(s)||seen.has(s.id)||P.hidden.includes(s.id))continue;
  seen.add(s.id);rows.push([g,s]);
  if(rows.length==4)break
 }
 return rows
}
async function refreshResume(){
 const owner=P.id,ids=resumeGames().map(([g])=>g.id),seq=++resumeRequest;
 if(!ids.length){checkpoints={};return}
 const next=await api('resumeMeta',{owner,ids,capture:P.previews!==false});
 if(seq!=resumeRequest||owner!=P.id||!next)return;
 checkpoints=next;
 if(tab=='Home'&&!modal)render()
}
function saveTime(ms){
 const d=new Date(ms),now=new Date();
 const clock=d.toLocaleTimeString([],{hour:'numeric',minute:'2-digit'});
 return d.toDateString()==now.toDateString()?clock:d.toLocaleDateString([],{month:'short',day:'numeric'})+' · '+clock
}
function resumeCard([g,s]){
 const meta=checkpoints[g.id]||{},live=isLive(g),linked=meta.linked&&!meta.save,other=active[g.id]&&!live;
 const state=!P.hardcore&&!meta.incompatible&&(meta.mode=='dolphin'||(meta.mode=='retro'&&P.autoState!==false));
 const action=live?'Resume':other?'Other player':!g.online?'Offline':state?meta.shared?'Review state':'Load state':g.kind==='steam'?'Open launcher':'Reopen';
 const line=linked?'Save unavailable':meta.save?'Saved '+saveTime(meta.save):'Played '+saveTime(touched(s));
 const art=img(meta.image)||img(P.meta[g.id]?.shots?.at(-1))||img(g.shots?.at(-1))||img(P.meta[g.id]?.art)||img(g.art);
 const title=[nm(g),g.platform,action,line,meta.file].filter(Boolean).join(' · ');
 return `<button class="resume-card ${live?'live':''}" ${data('resume',g.id)} aria-label="${q(title)}" title="${q(title)}">
  <span class="resume-visual ${meta.capture?'captured':''}">${art?`<img src="${art}" alt="" draggable="false">`:marks[g.platform]?`<img class="resume-mark" src="platforms/${marks[g.platform]}.svg" alt="">`:icon('gamepad-2',48)}</span>
  <span class="resume-copy"><span class="resume-action">${live?'<i></i>':icon(!g.online?'hard-drive':state?'history':'play',14)}${q(action)}</span><b>${q(nm(g))}</b><span class="resume-time">${q(line)}</span></span>
 </button>`
}
function resumeRow(){
 const rows=resumeGames();
 return `<section class="resume" aria-label="Resume game">${sect('Resume game',rows.length?btn('nav','Activity','history','History','ghost'):'')}
 ${rows.length?`<div class="resume-grid">${rows.map(resumeCard).join('')}</div>`:`<div class="resume-empty">${icon('gamepad-2',29)}<span>Your last four games will appear here. Press both sticks during a game to return to VibeHub.</span></div>`}</section>`
}
function home(){
 const all=shown(),online=all.filter(g=>g.online),pins=P.dock.map(id=>byID[id]).filter(g=>g&&!P.hidden.includes(g.id));
 let games=displayTools.group([...new Set([...pins,...online.filter(g=>g.platform=="Launchers"),...online.filter(g=>g.kind=='app'),...online])]).slice(0,Math.max(12,pins.length+online.filter(g=>g.platform=='Launchers').length));
 let systems=platforms().filter(x=>x!='Apps'&&x!='Emulators'&&x!='Launchers');
 if(classicMode())return classicHome(games,systems);
 let launch=games.length?`<div class="track" data-track="Quick launch">${games.map(g=>tile(g,true)).join('')}</div>`:btn('nav','Library','library','Open library');
 let consoles=systems.length?`<div class="console-grid">${systems.map((x,i)=>platformTile(x,i,all.filter(g=>g.platform==x))).join('')}</div>`:btn('addmenu','','folder-plus','Add games');
 return `<div class="landing ${resumeGames().length?'has-resumes':''}">${resumeRow()}<section aria-label="Quick launch">${sect('Quick launch','<div class="row">'+displayTools.editButton(games.length)+btn('addLauncher','','plus','Add launcher','ghost')+btn('filter','Ready','chevron-right','View all','ghost')+'</div>')}${launch}</section><section aria-label="Platforms">${sect('Platforms',btn('addmenu','','plus','Add games','ghost'))}${consoles}</section></div>`
}
function results(){
 let pool=filter=='Hidden'?G.filter(g=>P.hidden.includes(g.id)):shown(),f=P.folders.find(t=>t.id==folder);
 if(f)pool=pool.filter(g=>f.ids.includes(g.id));
 if(filter=='Favorites')pool=pool.filter(g=>P.fav.includes(g.id));
 else if(filter=='Recent')pool=recent();
 else if(filter=='Ready')pool=pool.filter(g=>extraTools.health(g)==='Ready');
 else if(filter=='Offline')pool=pool.filter(g=>!g.online);
 else if(filter=='Games')pool=pool.filter(g=>g.kind!='app');
 else if(platforms().includes(filter))pool=pool.filter(x=>x.platform==filter);
 if(displayTools.smart.includes(filter))pool=displayTools.match(filter,pool);
 if(query)pool=pool.filter(g=>[g.name,nm(g),g.platform,P.meta[g.id]?.notes].join(' ').toLowerCase().includes(query.toLowerCase()));
 let order=P.orders[P.layout+P.cols]||[],map=new Map(order.map((k,i)=>[k,i])),dur={},last={};
 for(let l of P.log){dur[l.id]=(dur[l.id]||0)+l.seconds;last[l.id]=Math.max(last[l.id]||0,l.begin)}
 if(P.sort=='Title')pool.sort((a,b)=>nm(a).localeCompare(nm(b)));
 else if(P.sort=='Most played')pool.sort((a,b)=>(dur[b.id]||0)-(dur[a.id]||0));
 else if(P.sort=='Last played')pool.sort((a,b)=>(last[b.id]||0)-(last[a.id]||0));
 else if(!displayTools.automatic(filter))pool.sort((a,b)=>(map.get(a.id)??999999)-(map.get(b.id)??999999)||Number(b.online)-Number(a.online));
 return displayTools.group(pool)
}
function library(){
 let f=P.folders.find(a=>a.id==folder),pool=results(),opts=['All','Ready','Games','Favorites','Recent','Offline','Hidden',...displayTools.smart,...platforms()],pg='',title=f?.name||(query?'Search results':'Library'),count=pool.length;
 if(P.layout=='Pages'){
  let n=displayTools.columns()*P.rows,pages=Math.max(1,Math.ceil(pool.length/n));page=Math.min(page,pages-1);pool=pool.slice(n*page,n*(page+1));
  pg=`<div class="row">${btn('page',-1,'chevron-left','','','Previous')}${page+1} / ${pages}${btn('page',1,'chevron-right','','','Next')}</div>`
 }
 return `<div class="row title wrap"><h1 class="grow ell">${q(title)} <small>${count}</small></h1>${pg}${f?btn('editFolder',f.id,'pencil','Edit'):''}${displayTools.editButton(count)}${btn('bulk','','list-checks',bulk?'Done':'Select')+btn('random','','shuffle','Random')+btn('addmenu','','plus','Add games','primary')}</div>
 <div class="row filters wrap">${f||query?btn('filter','All','x',query||'Leave collection'):select('filter',opts,filter)}${!f&&!query?btn('filter','Favorites','star','Favorites',filter=='Favorites'?'active':''):''}${select('sort',['Default','Title','Most played','Last played'],P.sort)}<div class="grow"></div>${select('layout',['Grid','Posters','Pages','Row','Cover flow'],P.layout)}${btn('zoom',1,'zoom-out','','','Smaller tiles')+btn('zoom',-1,'zoom-in','','','Larger tiles')}</div>
 ${bulk?`<div class="row filters wrap"><b>${selected.size} selected</b>${btn('selectAll','','check-check','All results')+btn('addTo','','folder-plus','Collect')+btn('batchFav','','star','Favorite')+btn('batchHide','','eye-off',filter=='Hidden'?'Unhide':'Hide')+(f?btn('batchOut',f.id,'folder-minus','Remove from collection'):'')}</div>`:''}
 ${pool.length?`<div class="grid ${P.layout=='Row'?'strip':P.layout=='Cover flow'?'flow':P.layout=='Posters'?'posters':''}">${pool.map(g=>tile(g)).join('')}</div>`:empty('library','No titles here',f?'Open a game’s details to add it to this collection.':'Try another filter or add games to your library.',btn('filter','All','layout-grid','View all'))}`
}
function collections(){
 let all=shown();
 return `<div class="title row between"><h1>Collections</h1>${btn('newFolder','','folder-plus','New collection','primary')}</div>${sect('My collections')}<div class="systems">${P.folders.map((f,i)=>systemTile(f.name,i,all.filter(g=>f.ids.includes(g.id)),f.id)).join('')}${btn('newFolder','','plus','Create collection')}</div>${sect('Smart folders')}<div class="systems">${['Favorites','Recent','Ready','Offline',...displayTools.smart,...platforms()].map((n,i)=>systemTile(n,i,n=='Favorites'?all.filter(g=>P.fav.includes(g.id)):n=='Recent'?recent():n=='Ready'?all.filter(g=>extraTools.health(g)==='Ready'):n=='Offline'?all.filter(g=>!g.online):displayTools.match(n,all))).join('')}</div>`
}
function stats(log){return `<div class="stats">${[[time(sum(log)),'Time played'],[log.length,'Sessions'],[new Set(log.map(x=>x.id)).size,'Titles opened']].map(([v,t])=>`<div class="panel"><small>${t}</small><b>${v}</b></div>`).join('')}</div>`}
function chart(log){
 let days=Array.from({length:7},(_,i)=>{let d=new Date();d.setDate(d.getDate()-6+i);return [d.toLocaleDateString(undefined,{weekday:'short'}),sum(log.filter(l=>new Date(l.begin).toDateString()==d.toDateString()))]});
 let max=Math.max(...days.map(x=>x[1]),1);
 return `<div class="chart inset">${days.map(([d,t])=>`<div class="bar"><small>${time(t)}</small><i style="height:${t/max*60}%"></i>${d}</div>`).join('')}</div>`
}
function activity(id=''){
 let log=sortedLog().filter(s=>!id||s.id==id);
 return (id?'':`<div class="title row between"><h1>Activity</h1>${btn('gallery','','images','Screenshot gallery')}</div>`)+stats(log)+sect('Last seven days')+chart(log)+sect('Session history')+`<div class="stack">${log.slice(0,80).map(s=>`<button ${data('details',s.id)} class="row between">${icon('gamepad-2')}<span class="grow ell" style="text-align:left">${q(byID[s.id]?nm(byID[s.id]):s.name)}</span><small>${date(s.begin)} · ${new Date(s.begin).toLocaleTimeString([],{hour:'numeric',minute:'2-digit'})}</small>${time(s.seconds)}</button>`).join('')||'<p>Play a title from Vibe to start your history.</p>'}</div>`
}
function render(reset=false){
 document.body.classList.toggle('at-home',tab=='Home');
 for(let mode of modes)document.body.classList.toggle('mode-'+mode,tab=='Home'&&classicMode()==mode);
 const customWall=img(P.wall);
 document.body.classList.toggle('lounge',tab=='Home'&&!classicMode()&&!customWall);
 document.body.style.setProperty('--wallpaper','url("'+(customWall||(classicMode()?'lounge-room.png':'lounge.png'))+'")');
 let pos=$main.scrollTop;chromeUI();$main.innerHTML=tab=='Home'?home():tab=='Library'?library():tab=='Collections'?collections():activity();$main.scrollTo({top:reset?0:pos,behavior:'instant'});
 // Keep the front edge of the coffee table just above the first row.
 const firstRow=$main.querySelector('.resume-grid,.resume-empty');
 if(firstRow&&!customWall)document.body.style.setProperty('--table-edge',Math.round(firstRow.getBoundingClientRect().top+$main.scrollTop)+'px');
 if(lastPad&&!modal){let b=$main.querySelector('.classic .current')||(tab=='Home'&&resumeFocus&&$$('.resume-card').find(t=>t.dataset.v===focusId))||(tab=='Home'&&lastPlatform&&$$('.platform').find(t=>t.dataset.v===lastPlatform))||$$('.tile').find(t=>t.dataset.v==focusId)||$main.querySelector('.resume-card,.tile,.platform,.system')||$main.querySelector('button');if(b)b.focus({preventScroll:!reset})}
 const pick=$main.querySelector('.pick.current');if(pick)pick.parentElement.scrollTop=pick.offsetTop-(pick.parentElement.clientHeight-pick.offsetHeight)*.38;
}
function go(to,f='All',dir='',search=''){
 if(to!='Home')lastPlatform='';fromHome=false;resumeFocus=false;
 close();tab=to;filter=f;folder=dir;query=search;page=0;focusId='';bulk=false;selected.clear();render(true)
}
function show(which,title,html,back=null){
 if(!modal)prev=document.activeElement;modal=which;overlay.hidden=false;stepBack=back;
 dialog.innerHTML=`<div class="row between"><h2>${q(title)}</h2>${btn('back','','x','','','Back')}</div>${html}`;
 dialog.scrollTop=0;
 if(lastPad)(dialog.querySelector('.filters button.active')||dialog.querySelector('button:not([data-a=back]),input,select,textarea'))?.focus({preventScroll:true})
}
function close(){if(!modal)return;overlay.hidden=true;dialog.innerHTML='';modal='';stepBack=null;prev?.focus?.({preventScroll:true});api('dismiss')}
function back(){if(modal==='saving'&&!dialog.querySelector('[data-a="cancelNext"]'))return toast('Wait for the save check to finish.');if(modal){api('dismiss');if(stepBack)stepBack();else close()}else if(bulk){bulk=false;selected.clear();render()}else if(fromHome&&tab=='Library'){lastPlatform=filter;go('Home')}else if(folder)go('Collections');else if(query||filter!='All')go('Library');else if(tab!='Home')go('Home');else api('min')}
function profiles(){
 show('profiles','Who’s playing?',`<div class="stack">${db.players.map(p=>`<div class="row"><button class="grow" ${data('switch',p.id)}>${avatar(p)}<span class="grow ell" style="text-align:left">${q(p.name)}</span>${p.id==P.id?icon('check'):''}<small>${time(sum(p.log))}</small></button>${btn('rename',p.id,'pencil','','','Edit player')}</div>`).join('')}${btn('rename','','user-plus','Add player','primary')}<p>Profiles share installed games. Each player has their own favorites, collections, layout and activity.</p></div>`)
}
function editProfile(id){
 let p=db.players.find(x=>x.id==id);editing=id;profileColor=p?.color||colors[db.players.length%8];
 show('profile',p?'Edit player':'Add player',`<div class="stack"><label>Display name<input id="name" maxlength="26" value="${q(p?.name)}" placeholder="Player ${db.players.length+1}"></label><small>Player color</small><div class="row">${swatches(profileColor)}</div>${btn('savePlayer','','check',p?'Save player':'Create and switch','primary')}</div>`,profiles)
}
function swatches(c){return colors.map(x=>`<button class="swatch ${x==c?'active':''}" ${data('color',x)} style="--col:${x}" aria-label="Choose color ${x}"><i></i></button>`).join('')}
function music(play){
 let el=$('#audio');el.volume=.22;if(!play||!img(P.music))el.pause();else{if(el.getAttribute('src')!=img(P.music))el.src=img(P.music);el.play().catch(()=>toast('Unable to play that track'))}
}
function musicPanel(){return `<div class="row inset">${btn('music','','music','Choose track')}${P.music?btn('musicToggle','','play','Play / pause'):''}<div class="grow"></div><small>System media</small>${[['prev','skip-back'],['play','play'],['next','skip-forward']].map(([v,i])=>btn('transport',v,i,'','',v)).join('')}</div>`}
function quick(){
 let running=Object.entries(active).filter(([id,s])=>byID[id]&&s.owner===P.id&&!s.detached);
 show('quick','Quick panel',`<div class="stack">${running.length?running.map(([id,s])=>`<div class="row">${option('play',id,'play',nm(byID[id]),time(s.seconds))}${btn('stop',id,'square','Close window')}</div>`).join(''):''}
 <div class="options">${option('addmenu','','folder-search','Find ROMs')+option('settings','System','settings-2','Startup & display')+option('profiles','','users','Switch player')+option('pad','','gamepad-2','Vibe Pad')+option('random','','shuffle','Random title')+option('gallery','','images','Screenshots')}</div>${displayTools.quick()}<div class="options">${extraTools.entry('addons','','archive','Add-ons & recovery','Saves, thumbnails and achievements')+extraTools.entry('notes','','library','What’s new','VibeHub '+version)}</div>${musicPanel()}
 <div class="row">${btn('transport','down','volume-1','Quieter')+btn('transport','up','volume-2','Louder')+btn('transport','mute','volume-x','Mute')}</div>
 <div class="options">${[['wifi','wifi','Wi-Fi'],['bt','bluetooth','Bluetooth'],['display','monitor','Display'],['quiet','bell-off','Notifications'],['audio','audio-lines','Sound'],['power','battery','Power'],['friends','messages-square','Steam friends'],['discord','message-circle','Discord']].map(([v,i,n])=>option('link',v,i,n)).join('')}</div></div>`)
}
function settings(which=settingsTab){
 settingsTab=which;
 let cfg=lib.cfg;
 let body=`<div class="row filters wrap">${['Appearance','Library','Emulators','System'].map(x=>btn('settings',x,'',x,x==which?'active':'')).join('')}</div>`;
 const setting=(t,desc,action)=>`<div class="row setting"><div class="grow"><b>${q(t)}</b><p>${q(desc)}</p></div>${action}</div>`;
 const toggle=(k,on)=>`<button class="switch ${on?'on':''}" aria-label="${q(k)}" ${data('toggle',k)}></button>`;
 if(which=='Appearance'){
  body+=setting('Home menu','Saved for this player. Use '+padGuide.label('A')+' to cycle styles.',select('menu',menuStyles,P.menu))+displayTools.appearance(setting)
  +setting('Accent color','Also used on your player icon.',`<div class="row">${swatches(P.color)}</div>`)
  +setting('Home wallpaper',img(P.wall)?'Custom wallpaper · Reset to return to Purple Lounge.':'Purple Lounge · Default background',btn('wall','','image','Browse')+(P.wall?btn('resetWall','','rotate-ccw','','','Reset'):''))
  +setting('Library layout','Drag tiles to reorder. Each size keeps its own order.',select('view',['Grid','Posters','Pages','Row','Cover flow'],P.layout))
  +setting('Columns and page rows','The grid adapts to smaller displays.',select('columns',[3,4,5,6,7,8,9,10],P.cols)+select('rows',[1,2,3,4,5],P.rows))
  +setting('Navigation sounds','Play a soft tone on selection.',toggle('sfx',P.sfx));
 }
 if(which=='Library'){
  body+=setting('Library setup','Link or move game folders, find apps and choose emulators.',btn('setup-start','','sliders-horizontal','Setup','primary')+(cfg.sources.length?btn('exportFolders','','download','Export map'):''))+
  `<div class="row wrap">${btn('scan','','refresh-cw','Rescan','primary')+btn('addmenu','','plus','Add games')+btn('filter','Hidden','eye-off','Hidden titles')}</div>`+
  setting('ES-DE game lists',lib.esPath||'Use local ES-DE settings and artwork.',toggle('esde',cfg.esde))+setting('Steam','Scan installed games and local artwork.',toggle('steam',cfg.steam))+
  sect('Game folders',btn('addmenu','','folder-plus','Browse…'))+cfg.sources.map(s=>setting(s.path,(s.platform||'Auto-detect')+(s.deep?' · Include subfolders':'')+' · '+(lib.counts[s.path]??'—')+' matched',btn('unlink',s.path,'folder-minus','Unlink'))).join('')+
  ((cfg.launchers||[]).length?sect('Launchers',btn('addLauncher','','plus','Add launcher'))+cfg.launchers.map(p=>setting(p,'Quick launch',btn('unlink',p,'minus','Unlink'))).join(''):'')+
  (cfg.manual.length?sect('Added files')+cfg.manual.map(p=>setting(p,'',btn('unlink',p,'minus','Unlink'))).join(''):'')+
  `<p style="margin-top:1rem">Unlinking affects every player and keeps your files on disk.</p>${lib.warnings.map(w=>`<div class="tag" style="margin-top:.6rem">${q(w)}</div>`).join('')}`
 }
 if(which=='Emulators'){
  let systems=[...new Set([...platforms().filter(x=>lib.systems.includes(x)),...Object.keys(cfg.players),...lib.systems])];
  body+=setting('Find emulators','Game folders are checked automatically. Add separate folders for other programs.',btn('setup-find','','folder-search','Find emulators'))+setupFlow.discoveries(lib.apps)+`<p>Check installed emulators and RetroArch cores for each platform. Choose a system to change its player.</p><div class="row" style="margin:1rem 0">${select('system',systems,systems[0])}${btn('playerConfig','','settings-2','Configure','primary')}</div>`+suggestedSystems(true)
 }
 if(which=='System'){
  body+=setting('VibeHub & Vibe Pad','Version '+version,extraTools.button('notes','','library','What’s new'))+
  setting('Add-ons & recovery','Ludusavi, thumbnails, achievements and save files',extraTools.button('addons','','archive','Manage'))+
  setting('Start Hub with Windows','Open your library when you sign in.',toggle('start',appStart))+setting('Start Pad with Windows','Run desktop controls quietly in the system tray.',toggle('padStart',padStart))+setting('Open Hub full screen','Apply every time Hub starts.',toggle('launchFull',launchFull))+setting('Full screen now','Switch this window or press F11.',toggle('full',full))+
  setting('Game previews','Keep one local image per recent game. Windows may outline the captured window.',toggle('previews',P.previews!==false))+
  setting('RetroArch checkpoints','Use a separate state folder for this player. Compatible cores save on clean exit.',toggle('autoState',P.autoState!==false))+
  setting('Private RetroArch in-game saves','With checkpoints on, use a separate save folder for this player. Existing shared saves stay in place.',toggle('privateSaves',!!P.privateSaves))+
  setting('Controller and keyboard',(lastStatus.connected?padGuide.title()+' connected. ':'')+'Manage controller labels, pointer speed and QWERTY.'+(lastStatus.desktop===false?' Desktop controls unavailable. Connect desktop in Vibe Pad.':'')+'',btn('pad','','gamepad-2','Vibe Pad'))+
  setting('Player backup','Profiles, art and music only. Back up game saves separately in Add-ons & recovery.',btn('backup','','archive','Export')+btn('restore','','archive-restore','Restore'))+
  setting('Local data','Library settings and profile files.',btn('link','data','folder','Open folder'))+sect('Controller shortcuts')+
  padGuide.label('<p>Left stick or D-pad moves. A selects. B goes back. X toggles a favorite. Y opens details. Use the bumpers to change tabs, Menu for quick controls, and View for search. Press both sticks to return from a game. Right-click a tile for details.</p>')
 }
 show('settings','Settings  ·  v'+version,body)
}
let configSystem='',sourcePage=0;
function suggestedSystems(all=false){
 let roms=G.filter(g=>g.kind=='rom'),keys=[...new Set([...roms.map(g=>g.platform),...(all?Object.keys(lib.cfg.players):[])])];
 return `<div class="options">${keys.map(sys=>{
  let found=roms.filter(g=>g.platform==sys),choice=lib.suggestions[sys]?.[0],sub=choice?.title||'Choose an emulator';
  let state=choice?.current&&choice?.installed?'Configured':choice?.installed?'Installed':'Setup needed';
  return option('playerConfig',sys,choice?.installed?'circle-check':'cpu',sys+(found.length?' · '+found.length:''),sub+' · '+state)
 }).join('')}</div>`
}
function config(sys){
 configSystem=sys;
 let p=lib.cfg.players[sys],choices=lib.suggestions[sys]||[];
 let cards=choices.map(c=>`<div class="inset row"><div class="grow"><h3>${q(c.title)}</h3><p style="white-space:pre-line;font-size:.88rem;overflow-wrap:anywhere">${q(c.note)}</p></div>${c.current&&c.installed?'<span class="tag">In use</span>':c.installed?btn('usePlayer',c.key,'check','Use this','primary'):''}</div>`).join('');
 let retro=G.find(g=>g.name=='RetroArch'&&g.kind=='app');
 show('config',sys,`<div class="stack">${cards||'<p>Choose an emulator or launcher for this platform.</p>'}
 ${choices.some(c=>c.title.startsWith('RetroArch'))?`<div class="row wrap">${retro?btn('play',retro.id,'gamepad-2','Open RetroArch'):''}${btn('link','cores','book-open','Core installation guide')}</div>`:''}
 <h3>Custom setup</h3><small style="overflow-wrap:anywhere">${q(p?.exe||'Choose an emulator or launcher on your PC.')}</small><label>Launch arguments<input id="args" value="${q(p?.args??'"{rom}"')}"></label><small>Use "{rom}" for the file, "{folder}" for its directory or {none} for no arguments. Applies to all players.</small><div class="row wrap">${btn('exe',sys,'folder-open','Choose program')+(p?btn('args',sys,'check','Save arguments','primary'):'')}</div></div>`,()=>settings('Emulators'))
}
function scanResults(){
 let roms=G.filter(g=>g.kind=='rom'),online=roms.filter(g=>g.online),pending=Object.keys(lib.review).length;
 show('matches','ROM scan results',`<div class="stack">
 <div class="stats">${[[online.length,'Found'],[roms.length-online.length,'Offline'],[pending,'Need review']].map(([n,t])=>`<div class="inset"><small>${t}</small><b>${n}</b></div>`).join('')}</div>
 <div class="row wrap">${btn('filter','Games','library','View games','primary')+(pending?btn('review','0','file-question','Review files'):'')+btn('addmenu','','folder-plus','Add more folders')}</div>
 ${lib.warnings.map(w=>`<small>${q(w)}</small>`).join('')}
 ${setupFlow.discoveries(lib.apps,btn('setup-find','','folder-plus','Emulator folders'))}
 <h3>Suggested emulators and cores</h3>${roms.length?suggestedSystems():option('settings','Emulators','cpu','Browse emulator settings')}
 <small>Choose a system to see options. ZIP files may need extracting before launch. No games or plug-ins are downloaded.</small></div>`,addmenu)
}
function reviewFiles(index){
 let files=Object.entries(lib.review);if(!files.length)return scanResults();
 sourcePage=Math.max(0,Math.min(files.length-1,index));let [id,path]=files[sourcePage];
 let hint=/\.pkg$/i.test(path)?'PlayStation 5':/\.xvc$|MicrosoftGame\.config$/i.test(path)?'Xbox Series X|S':lib.systems[0];
 show('review','Choose the platform',`<div class="stack"><small>File ${sourcePage+1} of ${files.length}</small><div class="inset" style="overflow-wrap:anywhere">${q(path)}</div><p>Only add this file if you recognize it as a game.</p>
 ${select('classPlatform',lib.systems,hint)}<div class="row wrap">${btn('classify',id,'check','Add to library','primary')+btn('review',sourcePage-1,'chevron-left','Previous')+btn('review',sourcePage+1,'chevron-right','Next')}</div></div>`,scanResults)
}
function addmenu(){
 show('add','Find games',`<div class="stack"><div class="inset stack"><h3>Scan game folders</h3><p>Choose one or more folders or drives. Hub detects emulators alongside your games. Add more folders to include another drive.</p>
 ${btn('addFolder','','folder-open','Choose folders…','primary')}
 <div class="row between">${select('platform',['Auto-detect',...lib.systems],'Auto-detect')}<label style="flex-direction:row"><input type="checkbox" id="deep" checked>Include subfolders</label></div></div>
 <div class="options">${option('setup-find','','cpu','Add emulator folders','Detect programs in other locations')+option('setup-start','','sliders-horizontal','Library setup','Relink folders and choose emulators')+option('addLauncher','','rocket','Add launcher','Windows app or shortcut')+option('add','','file-plus-2','Choose individual files','Games, programs or shortcuts')+option('scan','','refresh-cw','Rescan saved folders',lib.cfg.sources.length+' selected locations')+option('matches','','cpu','Emulators and cores',Object.keys(lib.review).length+' files to review')+option('settings','Library','folders','Manage locations','View or unlink folders')}</div>
 ${lib.cfg.sources.map(s=>`<small class="ell">${q(s.path)} · ${q(s.platform||'Auto-detect')}</small>`).join('')}</div>`)
}
function shots(g){return [...(g.shots||[]),...(P.meta[g.id]?.shots||[])].filter(img)}
function galleries(games){
 let pics=games.flatMap(g=>shots(g).map(path=>`<button class="shot" ${data('photo',path)} title="${q(nm(g))}"><img loading="lazy" src="${img(path)}"></button>`));
 return pics.length?`<div class="options">${pics.join('')}</div>`:'<p>Open a title’s Media tab to attach screenshots from your PC.</p>'
}
function details(id,t='Overview'){
 let g=byID[id];if(!g)return toast('This title is no longer in the library');
 context=id;gameTab=t;let m=P.meta[id]||{},f=P.fav.includes(id),pin=P.dock.includes(id),h=P.hidden.includes(id);
 let ttl=nm(g);
 let body=`<div class="detail">${cover(g)}<div class="stack"><small>${q(g.platform)} · ${q(extraTools.health(g))}</small><h2>${q(ttl)}</h2><div class="row wrap">${g.online?btn('play',id,'play',active[id]?.owner===P.id?'Resume':active[id]?'Switch player':'Launch','primary'):btn('scan','','refresh-cw','Rescan','primary')}${btn('fav',id,'star',f?'Unfavorite':'Favorite')+btn('pin',id,pin?'pin-off':'pin',pin?'Unpin':'Pin')}${displayTools.discButton(id)}</div></div></div>
 <div class="row filters wrap">${['Overview','Media','Activity','Achievements'].map(t=>btn('gameTab',t,'',t,t==gameTab?'active':'')).join('')}</div>`;
 if(t=='Overview')body+=`<div class="stack">${!g.online?'<p>Reconnect the game drive and rescan, or add the file from its current location.</p>':''}<p>${q(m.desc||g.summary)}</p>${m.notes?`<div class="inset">${q(m.notes)}</div>`:''}<small style="overflow-wrap:anywhere">${q(g.path)}</small><div class="options">${option('addTo',id,'folder-plus','Collections')+option('edit',id,'pencil','Edit details')+option('hide',id,h?'eye':'eye-off',h?'Restore to library':'Hide for this player')+(g.kind=='rom'?option('playerConfig',g.platform,'cpu','Emulator',lib.cfg.players[g.platform]?.exe.split('\\').pop()||'Choose a player'):'')+(g.kind!='app'?option('link','time','clock','HowLongToBeat')+option('link','trailer','film','Find a trailer'):'')+(active[id]?.owner===P.id&&!active[id]?.detached?option('stop',id,'square','Close window'):'')}</div></div>`;
 if(t=='Overview'&&g.kind!='app'){
  let cp=checkpoints[id];
  body+='<div class="options">'+(g.kind=='rom'?extraTools.entry('health',id,'cpu','Launch check',extraTools.health(g)+' · Set a game override'):'')+extraTools.entry('backups',id,'archive','Save & backup',m.automatic?'Automatic backups on':'Recovery and local backup')+'</div>';
  body+=`<div class="inset row wrap" style="margin-top:1rem"><div class="grow"><b>Last save</b><p>${q(cp?.save?cp.file+' · '+saveTime(cp.save):'Link a save if the game manages its own files.')}</p><small>${cp?.image?cp.capture?'Window preview':'Save image':'Game artwork'} · ${cp?.incompatible?'Different core or version. Switch back or recover an earlier state.':'Use Continue in game for ordinary saves.'}</small></div>${btn('linkSave',id,'folder-open','Link save')+btn('unlinkSave',id,'rotate-ccw','Auto-detect')}</div>`
 }
 if(t=='Media')body+=`<div class="stack"><div class="row wrap">${btn('art',id,'image','Choose cover')+btn('findArt',id,'search','Steam artwork')+btn('shots',id,'images','Add screenshots')+(m.art?btn('clearArt',id,'rotate-ccw','Reset'):'')}</div>${galleries([g])}</div>`;
 if(t=='Activity')body+=activity(id);
 if(t=='Achievements')body+=extraTools.achievements(g)+progressTools.panel(g)+`<p>Open your achievement service to view its progress. You can also keep a personal completion checklist here.</p><div class="row" style="margin:1rem 0">${btn('link',g.steam?'achievements':'steam','trophy','Steam')+btn('link','retro','medal','RetroAchievements')}</div><div class="stack">${(m.goals||[]).map((o,i)=>option('goal',i,o.done?'check-circle':'circle',o.text,'',o.done)).join('')}<div class="row"><input id="goal" maxlength="90" placeholder="New goal">${btn('addGoal','','plus','Add')}</div></div>`;
 show('details','Title details',body)
}
let toCollect=[];
function collect(ids){
 if(!ids.length)return toast('Select at least one title');
 toCollect=ids;
 show('collect','Add to collections',`<div class="stack">${P.folders.map(f=>option('membership',f.id,'folder',f.name,ids.every(i=>f.ids.includes(i))?'Selected · press to remove':'Add here',ids.every(i=>f.ids.includes(i)))).join('')}${btn('newFolder','add','folder-plus','New collection')+btn('done','','check','Done','primary')}</div>`)
}
function editFolder(id,add=false){
 let f=P.folders.find(f=>f.id==id);editing=id;
 show('folder',id?'Edit collection':'New collection',`<div class="stack"><label>Collection name<input id="name" maxlength="45" value="${q(f?.name)}" placeholder="Weekend games"></label>${btn('saveFolder',add?'add':'','check','Save','primary')+(id?btn('removeFolder',id,'folder-minus','Remove collection'):'')}</div>`)
}
function search(){
 show('search','Search library',`<div class="stack"><input id="search" autocomplete="off" value="${q(query)}" maxlength="80" placeholder="Game, platform or note">${btn('results','','search','Search','primary')}</div>`);$('#search').focus();if(lastPad)api('keyboard')
}
async function rescan(op='scan',params={}){
 let old=modal;
 if(op=='scan')toast('Scanning game folders…');
 let fresh=await api(op,params);if(!fresh)return;
 setLib(fresh);refreshResume();close();render();toast(G.length+' titles · '+G.filter(x=>x.online).length+' available');
 if(op=='addLauncher'){classicGroup=0;classicIndex=0;go('Home');toast('Launcher added to Quick launch');return}
 if(op=='addFolder'||op=='scan')scanResults();else if(op=='classify')reviewFiles(sourcePage);else if(op=='usePlayer'){config(params.system);toast('Emulator selected for '+params.system)}else if(old=='settings')settings();else if(op=='player')settings('Emulators');else if(op=='add')go('Library')
}
function beep(){
 if(!P.sfx)return;
 try{let c=audioCtx??=new AudioContext(),o=c.createOscillator(),g=c.createGain();o.connect(g);g.connect(c.destination);o.frequency.value=620;g.gain.value=.025;g.gain.exponentialRampToValueAtTime(.0001,c.currentTime+.08);o.start();o.stop(c.currentTime+.085)}catch{}
}
async function act(a,v=''){
 if(progressTools.handle(a,v)||displayTools.handle(a,v))return;
 if(a.startsWith('extra-'))return extraTools.run(a.slice(6),v);
 if(a.startsWith('setup-'))return setupFlow.run(a.slice(6),v);
 if(a==='exportFolders'){if(await api(a))toast('Game folder map exported');return}
 let g=byID[v],m=()=>P.meta[context]??={},fld=P.folders.find(x=>x.id==v),title=byID[context]?nm(byID[context]):'';
 if(!P)return;
 switch(a){
  case 'classicGroup':classicGroup=+v;classicIndex=0;return render(true);
  case 'cancelNext':return close();case 'back':return back();case 'done':close();render();return;
  case 'close':case 'min':return api(a);case 'pad':return api('companion');case 'transport':return api(a,{key:v});
  case 'link':return api('link',{key:v,title,game:byID[context]?.steam||''});
  case 'full':full=await api('full');render();if(modal=='settings')settings();return;
  case 'platform':go('Library',v);fromHome=true;return;
  case 'nav':return go(v);case 'filter':return go('Library',v);case 'folder':return go('Library','All',v);
  case 'settings':return settings(v||settingsTab);case 'quick':return quick();case 'profiles':return profiles();
  case 'search':return search();case 'results':return go('Library','All','',$('#search').value.trim());
  case 'rename':return editProfile(v);
  case 'color':if(modal=='profile'){profileColor=v;$$('.swatch').forEach(b=>b.classList.toggle('active',b.dataset.v==v));return}P.color=v;save();render();settings();return;
  case 'savePlayer':{
   let name=$('#name').value.trim();if(!name)return toast('Enter a player name');
   let p=db.players.find(x=>x.id==editing);if(!p){p=player();db.players.push(p)}
   p.name=name;p.color=profileColor;if(!editing||P.id==editing)return act('switch',p.id);save();profiles();return
  }
  case 'switch':db.current=v;useDb(db);go('Home');toast('Playing as '+P.name);return;
  case 'bulk':bulk=!bulk;selected.clear();render();return;
  case 'selectAll':selected=new Set(results().map(g=>g.id));render();return;
  case 'batchHide':case 'batchFav':case 'batchOut':
   if(!selected.size)return toast('Select at least one title');
   for(let id of selected){
    if(a=='batchHide'){if(P.hidden.includes(id)!=(filter!='Hidden'))flip(P.hidden,id)}
    if(a=='batchFav'&&!P.fav.includes(id))P.fav.push(id);
    if(a=='batchOut')fld.ids=fld.ids.filter(x=>x!=id)
   }
   bulk=false;selected.clear();break;
  case 'linkSave':case 'unlinkSave':{
   if(await api('linkSave',{game:v,owner:P.id,clear:a=='unlinkSave'})){
    const info=await api('resumeMeta',{owner:P.id,ids:[v],capture:P.previews!==false});Object.assign(checkpoints,info);render();details(v);toast(a=='linkSave'?'Save linked':'Using automatic save detection')
   }return
  }
  case 'resume':
   focusId=v;resumeFocus=true;
   if(!isLive(g)&&(!g.online||g.kind=='rom'&&!extraTools.handler(g)))return details(v);
   return act('continue',v);
  case 'game':
   focusId=v;
   if(bulk){if(selected.has(v))selected.delete(v);else selected.add(v);render();return}
   if(!g.online||g.kind=='rom'&&!extraTools.handler(g))return details(v);
   return act('play',v);
  case 'continue':case 'play':
   return extraTools.launch(g,a==='continue');
  case 'stop':return show('confirm','Close this window?',`<div class="stack"><p>Save your progress in the game first. Vibe will ask the app to close normally.</p>${btn('confirmStop',v,'square','Request close','primary')}</div>`);
  case 'confirmStop':{
    let response=await api('stop',{game:v,owner:P.id,session:active[v]?.key});close();if(response==='manual')toast('Save and quit in the game.');return
   }
  case 'random':{
   let choices=(tab=='Library'?results():shown()).filter(g=>g.online),games=choices.filter(g=>g.kind!='app');
   if(games.length)choices=games;
   if(!choices.length)return toast('No available titles in this view');
   return details(choices[Math.floor(Math.random()*choices.length)].id)
  }
  case 'details':return details(v);case 'gameTab':return details(context,v);
  case 'fav':case 'pin':case 'hide':{
   let target=a=='fav'?P.fav:a=='pin'?P.dock:P.hidden;
   flip(target,v);let on=target.includes(v);
   save();render();
   if(a=='hide')close();else if(modal=='details')details(v,gameTab);
   toast(a=='fav'?(on?'Added to favorites':'Removed from favorites'):a=='pin'?(on?'Pinned to Quick launch':'Unpinned'):(on?'Hidden for '+P.name:'Restored'));return
  }
  case 'newFolder':return editFolder('',v=='add');case 'editFolder':return editFolder(v);
  case 'addTo':return collect(v?[v]:[...selected]);case 'membership':
   if(toCollect.every(i=>fld.ids.includes(i)))fld.ids=fld.ids.filter(i=>!toCollect.includes(i));else fld.ids=[...new Set([...fld.ids,...toCollect])];
   save();render();collect(toCollect);return;
  case 'saveFolder':{
   let name=$('#name').value.trim();if(!name)return toast('Enter a collection name');
   let f=P.folders.find(x=>x.id==editing);if(f)f.name=name;else P.folders.push({id:uid(),name,ids:v=='add'?[...toCollect]:[]});
   close();toast('Collection saved');break
  }
  case 'removeFolder':return show('confirm','Remove this collection?',`<div class="stack"><p>All games stay in your library.</p>${btn('confirmRemove',v,'folder-minus','Remove collection')}</div>`);
  case 'confirmRemove':P.folders=P.folders.filter(x=>x.id!=v);save();go('Collections');return;
  case 'zoom':P.cols=Math.min(10,Math.max(3,P.cols+(+v)));page=0;break;
  case 'page':page=Math.max(0,page+(+v));render(true);return;
  case 'toggle':
   if(v=='start'){await api('startup',{v:!appStart});appStart=!appStart}
   else if(v=='padStart')padStart=await api('padStart',{v:!padStart});
   else if(v=='launchFull')launchFull=await api('launchFull',{v:!launchFull});
   else if(v=='full')return act('full');
   else if(v=='sfx'||v=='privateSaves')P[v]=!P[v];
   else if(v=='previews'||v=='autoState'){P[v]=P[v]===false;if(v=='previews')await api('previewSetting',{owner:P.id,capture:P[v]});refreshResume();render()}
   else return rescan('source',{system:v,v:!lib.cfg[v]});
   save();settings();if(lastPad)dialog.querySelector('button[data-a="toggle"][data-v="'+v+'"]')?.focus();return;
  case 'wall':case 'resetWall':case 'music':{
   let file=a=='resetWall'?['']:await api(a=='music'?'music':'art');if(!file)return;
   if(a=='music'){P.music=file[0];music(true)}else P.wall=file[0];
   save();render();if(modal=='quick')quick();if(modal=='settings')settings();return
  }
  case 'musicToggle':music($('#audio').paused);return;
  case 'backup':await save();return api('backup');
  case 'restore':{let restored=await api('restore');if(restored){useDb(restored);go('Home')}return}
  case 'matches':return scanResults();
  case 'review':return reviewFiles(+v);
  case 'classify':return rescan('classify',{game:v,system:$('#classPlatform').value});
  case 'usePlayer':return rescan('usePlayer',{system:configSystem,key:v});
  case 'scan':case 'addLauncher':case 'add':return rescan(a);
  case 'addFolder':return rescan(a,{system:$('#platform').selectedIndex?$('#platform').value:'',deep:$('#deep').checked});
  case 'unlink':return rescan('unlink',{path:v});case 'addmenu':return addmenu();
  case 'playerConfig':return config(v||$('#system').value);
  case 'exe':case 'args':return rescan('player',{system:v,browse:a=='exe',args:$('#args').value});
  case 'edit':return show('edit','Edit title',`<div class="stack"><label>Title<input id="name" value="${q(title)}" maxlength="140"></label><label>Description<textarea id="desc" rows="4">${q(m().desc||g.summary)}</textarea></label><label>Personal notes<textarea id="notes" rows="3">${q(m().notes)}</textarea></label>${btn('editSave',v,'check','Save','primary')}</div>`,()=>details(v));
  case 'editSave':Object.assign(m(),{name:$('#name').value.trim(),desc:$('#desc').value.trim(),notes:$('#notes').value.trim()});save();render();details(v);return;
  case 'goal':case 'addGoal':{
   let list=m().goals??=[];
   if(a=='addGoal'){let t=$('#goal').value.trim();if(t)list.push({text:t,done:false})}else list[v].done=!list[v].done;
   save();details(context,'Achievements');return
  }
  case 'gallery':context='';return show('gallery','Screenshot gallery',galleries(shown()));
  case 'photo':return show('photo','Screenshot',`<img style="width:100%;max-height:70vh;object-fit:contain" src="${img(v)}">`,()=>context?details(context,'Media'):act('gallery'));
  case 'art':case 'shots':case 'clearArt':{
   let files=a=='clearArt'?['']:await api(a);if(!files)return;
   if(a=='shots')m().shots=[...(m().shots||[]),...files];else m().art=files[0];
   save();render();details(v,'Media');return
  }
  case 'findArt':return show('lookup','Search Steam artwork',`<div class="stack"><p>Search sends this title to the Steam store.</p><input id="artName" value="${q(title)}">${btn('artResults','','search','Search Steam','primary')}<div id="artResults" class="options"></div></div>`,()=>details(context,'Media'));
  case 'artResults':{
   let box=$('#artResults');box.textContent='Searching…';
   try{let r=await api('searchArt',{title:$('#artName').value});box.innerHTML=r?.length?r.map(x=>option('getArt',x.id,'image',x.name,'Import cover and description')).join(''):'No matches'}catch{box.textContent='The Steam store is unavailable.'}return
  }
  case 'getArt':{
   let obj=m(),id=context;toast('Fetching artwork…');let result=await api('getArt',{game:v});Object.assign(obj,result);save();render();if(modal=='lookup'&&id==context)details(context,'Media');return
  }
 }
 save();render()
}
document.addEventListener('click',e=>{
 if(e.target===overlay)return back();if(modal==='setup'&&!dialog.contains(e.target))return;const b=e.target.closest('[data-a]');if(!b)return;
 beep();act(b.dataset.a,b.dataset.v)
});
document.addEventListener('contextmenu',e=>{e.preventDefault();let t=e.target.closest('.tile,.resume-card');if(t)details(t.dataset.v)});
document.addEventListener('change',e=>{
 let el=e.target,v=el.value,id=el.id;
 if(id=='filter')return go('Library',v);
 if(['menu','sort','layout','rows','columns','view'].includes(id)){
 P[id=='view'?'layout':id=='columns'?'cols':id]=['rows','columns'].includes(id)?+v:v;page=0;save();render();if(modal=='settings')settings()
 }
});
document.addEventListener('dragstart',e=>{let b=e.target.closest('.tile');if(b){drag=b.dataset.v;e.dataTransfer.setData('text/plain',drag)}});
document.addEventListener('dragover',e=>{if(drag)e.preventDefault()});
document.addEventListener('dragend',()=>drag='');
document.addEventListener('drop',e=>{
 e.preventDefault();let t=e.target.closest('.tile');if(!t||!drag||t.dataset.v==drag)return;
 let key=P.layout+P.cols,order=tab=='Home'?$$('.track[data-track="Quick launch"] .tile').map(x=>x.dataset.v):[...new Set([...results().map(x=>x.id),...G.map(g=>g.id)])];
 let dest=order.indexOf(t.dataset.v);if(dest<0||!order.includes(drag))return;
 order.splice(order.indexOf(drag),1);order.splice(dest,0,drag);
 if(tab=='Home')P.dock=order;else{P.orders[key]=order;P.sort='Default'}drag='';save();render()
})
function move(dir){
 let el=document.activeElement,root=modal?dialog:document;
 let buttons=[...root.querySelectorAll('button:not(:disabled),input,select,textarea')].filter(x=>x.offsetWidth&&x.offsetHeight);
 if(!buttons.includes(el)){(root.querySelector('.resume-card,.tile,.platform')||root.querySelector('button:not([data-a=back])')||buttons[0])?.focus();return}
 if(!modal&&tab=='Home'&&(dir=='down'&&el.classList.contains('resume-card')||dir=='up'&&el.classList.contains('tile'))){
  let candidates=$$(dir=='up'?'.resume-card':'.track .tile').filter(b=>{let a=b.getBoundingClientRect();return a.left>=0&&a.right<=innerWidth});
  let center=b=>{let r=b.getBoundingClientRect();return r.left+r.width/2},x=center(el);
  if(candidates.length){let pick=candidates.sort((a,b)=>Math.abs(center(a)-x)-Math.abs(center(b)-x))[0];pick.focus({preventScroll:true});pick.scrollIntoView({block:'nearest',inline:'nearest'});return}
 }
 if(!modal&&tab=='Home'&&(dir=='down'&&el.classList.contains('tile')||dir=='up'&&el.classList.contains('platform'))){
  const targets=dir=='down'?$$('.platform'):$$('.track .tile');
  let r=el.getBoundingClientRect(),x=r.left+r.width/2,y=r.top+r.height/2;
  if(!targets.length)return;
  let list=targets.filter(item=>{let b=item.getBoundingClientRect();return dir=='down'||(b.left>=0&&b.right<innerWidth)});
  if(!list.length)list=targets;
  let cost=b=>{let a=b.getBoundingClientRect();return Math.abs(a.left+a.width/2-x)+Math.abs(a.top+a.height/2-y)*2};
  if(dir=='down'||!$$('.platform').some(t=>t.getBoundingClientRect().bottom<r.top)){
   let nearest=list.sort((a,b)=>cost(a)-cost(b))[0];
   nearest.focus({preventScroll:true});nearest.scrollIntoView({block:'nearest',inline:'nearest',behavior:'instant'});return;
  }
 }
 let r=el.getBoundingClientRect(),best,score=1e10,horiz=dir=='left'||dir=='right',sign=dir=='left'||dir=='up'?-1:1;
 for(let b of buttons){
  if(b==el)continue;
  let a=b.getBoundingClientRect(),x=a.left+a.width/2-r.left-r.width/2,y=a.top+a.height/2-r.top-r.height/2;
  let along=(horiz?x:y)*sign,cross=Math.abs(horiz?y:x);
  if(along<3)continue;
  let overlap=horiz?a.bottom>r.top+3&&a.top<r.bottom-3:a.right>r.left+3&&a.left<r.right-3;
  let dist=along+cross*(overlap?.36:2.65);
  if(b.closest('header,footer')&&el.closest('main')&&horiz)continue;
  if(!horiz&&el.closest('main')&&b.closest('footer')&&$main.scrollHeight-$main.scrollTop>$main.clientHeight+15)dist+=2000;
  if(!horiz&&el.closest('main')&&b.closest('header')&&$main.scrollTop>30)dist+=2000;
  if(dist<score){best=b;score=dist}
 }
 if(best){best.focus({preventScroll:true});best.scrollIntoView({block:'nearest',inline:'nearest',behavior:'instant'});if(best.classList.contains('tile'))focusId=best.dataset.v}
}
function control(k){
 const el=document.activeElement,id=['game','resume'].includes(el?.dataset?.a)?el.dataset.v:'';
 lastPad=true;document.body.classList.add('padmode');
 if(progressTools.control(k)||displayTools.control(k))return;
 if(k=='b')return back();
 if(!modal&&tab=='Home'&&classicMode()&&['left','right','up','down'].includes(k)&&!el.closest('header,footer'))return classicMove(k);
 if(['lt','rt'].includes(k)&&el.matches('select')){
  el.selectedIndex=(el.selectedIndex+(k=='rt'?1:-1)+el.options.length)%el.options.length;
  el.dispatchEvent(new Event('change',{bubbles:true}));document.getElementById(el.id)?.focus();return
 }
 if(['right','left','up','down'].includes(k))return move(k);
 if(k=='a'){
  if(el.matches('input:not([type=checkbox]),textarea')){api('keyboard');return}
  if(el.matches('select')){
   el.selectedIndex=(el.selectedIndex+1)%el.options.length;el.dispatchEvent(new Event('change',{bubbles:true}));document.getElementById(el.id)?.focus();return
  }
  if(el.matches('button,input')&&(!modal||dialog.contains(el)))el.click();else move('down');return
 }
 if(modal){if(k=='x'&&modal=='details')act('fav',context);if(k=='lb'||k=='rb'){
  let list=$$('.dialog .filters button'),i=list.findIndex(b=>b.classList.contains('active'));if(i>=0)list[(i+(k=='rb'?1:-1)+list.length)%list.length].click()
 }return}
 if(k=='x'&&id)act('fav',id);
 if(k=='y'){if(id)details(id);else act('profiles')}
 if(k=='lb'||k=='rb')go(tabs[(tabs.findIndex(t=>t[0]==tab)+(k=='rb'?1:3))%4][0]);
 if(k=='view')search();if(k=='menu')quick();
 if(k=='lt'||k=='rt'){let v=k=='rt'?1:-1;if(P.layout=='Pages'&&tab=='Library')act('page',v);else $main.scrollBy({top:v*$main.clientHeight*.72})}
}
document.addEventListener('focusin',e=>{
  if(tab!='Home'||modal)return;
  resumeFocus=e.target.classList.contains('resume-card');
  if(resumeFocus){focusId=e.target.dataset.v;lastPlatform=''}
  if(e.target.classList.contains('platform'))lastPlatform=e.target.dataset.v;
  if(e.target.classList.contains('tile')){focusId=e.target.dataset.v;lastPlatform=''}
 });
document.addEventListener('pointerdown',e=>{let pick=e.target.closest('.pick');if(pick)classicIndex=+pick.dataset.index;lastPad=false;document.body.classList.remove('padmode')});
document.addEventListener('keydown',e=>{
 if(!P)return;
 if(modal==='setup'&&e.key==='Tab'){
  e.preventDefault();let items=[...dialog.querySelectorAll('button,input,select')];items[(items.indexOf(document.activeElement)+(e.shiftKey?-1:1)+items.length)%items.length]?.focus();return
 }
 if(e.key=='F11'){e.preventDefault();act('full');return}
 if(e.key=='Escape'){e.preventDefault();return back()}
 if(e.target.matches('input,textarea,select')){
  if(e.key=='Enter'&&e.target.matches('input')){let a={profile:'savePlayer',search:'results',lookup:'artResults',details:'addGoal',folder:'saveFolder',edit:'editSave'}[modal];if(a){e.preventDefault();dialog.querySelector('[data-a="'+a+'"]')?.click()}}
  return
 }
 if(e.key.startsWith('Arrow')){e.preventDefault();control(e.key.slice(5).toLowerCase())}
 if(!modal&&(e.key=='/'||e.ctrlKey&&e.key.toLowerCase()=='f')){e.preventDefault();search()}
 if(['x','y'].includes(e.key.toLowerCase()))control(e.key.toLowerCase())
});
window.receive=d=>{
 if(d.backupGame)extraTools.recordBackup(d);
 if(d.notice&&(!d.backupOwner||d.backupOwner===P?.id))toast(d.notice);
 if(d.scanning)toast("Scanning folders for games and emulators…");
 if(d.refresh&&P){setLib(d.refresh);refreshResume();render();if(modal=='details'&&byID[context])details(context,gameTab);toast('Drives updated · '+G.filter(g=>g.online).length+' available')}
 if(d.status)status(d);
 if(d.key&&P)control(d.key);
 if(d.session&&db){
  let s=d.session,owner=db.players.find(p=>p.id==s.owner);if(!owner)return;
  let changed=d.end||d.parked||!active[s.id]||!active[s.id]?.last&&s.last;
  if(d.end)delete active[s.id];else active[s.id]=s;
  let i=owner.log.findIndex(l=>l.key==s.key);
  if(!s.detached&&touched(s)){if(i>=0)owner.log[i]=s;else owner.log.push(s);}
  save();
  if(d.parked&&P.id==s.owner){
   close();tab='Home';lastPlatform='';focusId=s.id;resumeFocus=true;lastPad=true;bulk=false;fromHome=false;
   document.body.classList.add('padmode');render(true)
  }
  if(changed&&!modal)render();
  if(changed&&s.owner==P.id&&byID[s.id]?.kind!='app')refreshResume()
 }
};
let resizeTimer;window.addEventListener('resize',()=>{clearTimeout(resizeTimer);resizeTimer=setTimeout(()=>{if(P)render()},120)});
window.addEventListener('focus',()=>{if(P&&!modal&&(tab=='Home'||tab=='Activity')){render();refreshResume()}});
document.addEventListener('pointerup',e=>{if(e.pointerType=='touch'&&e.target.closest('input:not([type=checkbox]),textarea'))e.target.focus()});
let version='';
api('init').then(({library,running=[],version:v,players,startup,padStart:ps,launchFull:lf,full:f})=>{version=v;setLib(library);active=Object.fromEntries(running.map(s=>[s.id,s]));appStart=startup;padStart=ps;launchFull=lf;full=f;lastPad=f;if(f)document.body.classList.add('padmode');useDb(players);render();if(!lib.cfg.setupVersion)setupFlow.run('start');else if(db.players.length>1)profiles()});
