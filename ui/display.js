/* Shared by the Windows and Linux Hub. Each preset keeps the player's own grid. */
const displayTools = (() => {
 const presets = {Standard:'monitor',TV:'tv',Handheld:'gamepad-2'};
 const preset = () => Object.hasOwn(presets,P.screenPreset) ? P.screenPreset : 'Standard';
 const smart = ['Unplayed favorites','Recently added'];
 const automatic = name => name==='Recent'||name===smart[1];

 function columns(){
  const size=preset();
  document.documentElement.dataset.screen=size;
  const width=size==='TV'?210:size==='Handheld'?176:142;
  const limit=Math.max(size==='Standard'?4:3,Math.floor(innerWidth/width));
  return Math.min(limit,P.cols);
 }
 function presetButtons(){
  const options=Object.entries(presets).map(([name,ic])=>
   `<button ${data('display-preset',name)} aria-pressed="${name===preset()}">${icon(ic,19)}${name}</button>`).join('');
  return '<div class="dt-presets row" role="group" aria-label="Display preset">'+options+'</div>';
 }
 function appearance(setting){
  const enabled=P.groupDiscs!==false;
  return setting('Display preset','Each preset remembers your library layout and tile size.',presetButtons())+
   setting('Group multi-disc games','Choose a disc when you open a game. Select mode lists individual files.',
    '<button class="switch '+(enabled?'on':'')+'" role="switch" aria-checked="'+enabled+'" aria-label="Group multi-disc games" '+data('display-group')+'></button>');
 }
 function changePreset(name){
  if(!Object.hasOwn(presets,name)||name===preset())return;
  const layouts=P.displayLayouts??={};
  layouts[preset()]={layout:P.layout,cols:P.cols,rows:P.rows};
  const next=layouts[name]||{layout:P.layout,cols:name==='TV'?5:name==='Handheld'?4:6,rows:name==='TV'?2:3};
  P.screenPreset=name;
  P.layout=next.layout;P.cols=next.cols;P.rows=next.rows;
  refreshSettings('[data-a="display-preset"][data-v="'+name+'"]');
 }
 function refreshSettings(selector){
  page=0;
  save();render();
  if(modal==='quick')quick();else settings('Appearance');
  dialog.querySelector(selector)?.focus();
 }

 // Group explicit disc markers only. Region, revision, folder and platform
 // remain part of the identity. Keep every physical game ID in the catalog.
 const token=/(^|[ ._\-()[\]])(?:disc|disk|cd)[ ._#-]*0*([1-9]\d?)(?:[ ._-]*of[ ._-]*0*[1-9]\d?)?(?=$|[ ._\-()[\]])/i;
 const strip=s=>s.replace(token,'$1').replace(/\(\s*\)|\[\s*\]/g,'')
  .replace(/^[\s._-]+|[\s._-]+$/g,'').replace(/[\s_]+/g,' ');
 let indexed,sets;
 function indexDiscs(){
  indexed=G;
  sets=new Map();
  const buckets=new Map();
  for(const g of G){
   if(g.kind!=='rom')continue;
   const path=(g.path||'').split(/[\\/]/),stem=path.pop().replace(/\.[^.]+$/,'');
   if(/\btrack[ ._-]*\d/i.test(stem))continue;
   const file=token.exec(stem),tag=file||token.exec(g.name);
   if(!tag)continue;
   const title=strip(file?stem:g.name);
   const key=JSON.stringify([g.platform,path.join('/'),title.toLowerCase()]);
   if(!buckets.has(key))buckets.set(key,[]);
   buckets.get(key).push({g,number:Number(tag[2]),title:title||path.at(-1)||g.name});
  }
  for(const discs of buckets.values()){
   if(discs.length<2||new Set(discs.map(d=>d.number)).size!==discs.length)continue;
   discs.sort((a,b)=>a.number-b.number);
   for(const disc of discs)sets.set(disc.g.id,discs);
  }
 }
 function family(g){
  if(!g||g.kind!=='rom'||P.groupDiscs===false)return;
  if(indexed!==G)indexDiscs();
  return sets.get(g.id);
 }
 function visibleDiscs(g){
  if(bulk||filter==='Hidden')return;
  const entries=family(g)?.filter(d=>!P.hidden.includes(d.g.id));
  if(entries?.length>1&&entries.some(d=>d.g.id===g.id))return entries;
 }
 function group(items){
  if(bulk||filter==='Hidden'||P.groupDiscs===false)return items;
  const positions=new Map(),result=[];
  for(const g of items){
   const set=family(g);
   if(!set){result.push(g);continue}
   if(!positions.has(set)){positions.set(set,result.length);result.push(g);continue}
   const i=positions.get(set),first=result[i];
   // A favorite should retain its star even when a different disc sorts first.
   if(Number(g.online)>Number(first.online)||
     (g.online===first.online&&P.fav.includes(g.id)&&!P.fav.includes(first.id)))result[i]=g;
  }
  return result;
 }
 function label(g){
  const discs=visibleDiscs(g);
  return discs?(P.meta[g.id]?.name||strip(g.name)||discs[0].title):nm(g);
 }
 function badge(g){
  const count=visibleDiscs(g)?.length;
  return count?'<span class="dt-count" aria-label="'+count+' discs">'+icon('disc-3',15)+count+'</span>':'';
 }
 function caption(g){
  const count=visibleDiscs(g)?.length;
  return g.platform+(count?' · '+count+' discs':'');
 }
 function discButton(id){
  const count=visibleDiscs(byID[id])?.length;
  return count?btn('display-discs',id,'disc-3',count+' discs'):'';
 }
 function chooseDisc(id,fromDetails=false){
  const g=byID[id],discs=visibleDiscs(g);
  if(!discs)return details(id);
  const rows=discs.map(({g,number})=>{
   const act=active[g.id]?.owner===P.id?'Resume':active[g.id]?'Switch player':
    !g.online?'Offline':!extraTools.handler(g)?'Set up emulator':'Launch';
   const file=g.path?.split(/[\\/]/).pop()||nm(g);
   return '<div class="row">'+option('display-start',g.id,'disc-3','Disc '+number+' · '+act,file)+
    btn('display-info',g.id,'info','','','Details for disc '+number)+'</div>';
  }).join('');
  show('discs',label(g),'<div class="stack dt-discs"><p>'+q(g.platform)+' · Choose a disc</p>'+rows+'</div>',
   fromDetails?()=>details(id):null);
  if(lastPad){
   const i=discs.findIndex(d=>d.g.online);
   if(i>0)dialog.querySelectorAll('[data-a="display-start"]')[i].focus();
  }
 }
 function match(name,items){
  if(name===smart[0]){
   const played=new Set(P.log.map(s=>s.id)),favorites=new Set(P.fav);
   return items.filter(g=>favorites.has(g.id)&&!played.has(g.id)&&!family(g)?.some(d=>played.has(d.g.id)));
  }
  if(name===smart[1]){
   const cutoff=Date.now()-30*86400000;
   return items.filter(g=>g.added>=cutoff).sort((a,b)=>b.added-a.added);
  }
  return items.filter(g=>g.platform===name);
 }

 // The editor owns a temporary array. A move touches the profile only on Place.
 let edit=null;
 const canEdit=()=>!bulk&&(tab==='Home'||(tab==='Library'&&!automatic(filter)));
 const editButton=count=>count>1&&canEdit()?btn('display-order','','move',tab==='Home'?'':'Edit order',tab==='Home'?'ghost':'','Edit order'):'';
 const currentItems=()=>tab==='Library'?results():$$('main .track .tile,main .classic .pick[data-a="game"]').map(el=>byID[el.dataset.v]).filter(Boolean);
 function quickRow(){
  const action=canEdit()&&currentItems().length>1?
   option('display-order','','move','Edit order',tab==='Home'?'Quick launch':'Library'):'<b>Display preset</b>';
  return '<div class="row wrap between dt-quick">'+action+presetButtons()+'</div>';
 }
 function startEdit(){
  if(!canEdit())return;
  const items=currentItems();
  if(items.length<2)return;
  const index=Math.max(0,items.findIndex(g=>g.id===focusId));
  const tiles=items.map(g=>'<button class="dt-item" '+data('display-move',g.id)+' title="'+q(label(g))+
   '">'+cover(g)+badge(g)+'<span class="ell">'+q(label(g))+'</span></button>').join('');
  const help='<div class="row dt-help wrap"><div class="grow ell" aria-live="polite"></div><div class="row dt-keys"></div></div>';
  const grid='<div class="dt-grid">'+tiles+'</div>';
  edit={items,index,origin:-1,owner:P.id,source:G};
  show('arrange',tab==='Home'?'Edit order · Quick launch':'Edit order · Library',
   '<div class="dt-editor">'+help+grid+'</div>',cancelOrExit);
  edit.grid=dialog.querySelector('.dt-grid');
  edit.help=dialog.querySelector('.dt-help');
  highlight(index);
 }
 function highlight(index){
  const moving=edit.origin>=0;
  edit.index=index;
  const button=edit.grid.children[index];
  edit.grid.querySelector('.held')?.classList.remove('held');
  if(moving)button.classList.add('held');
  edit.help.firstElementChild.textContent=(index+1)+' / '+edit.items.length+'   ·   '+label(edit.items[index]);
  edit.help.lastElementChild.innerHTML=ctrl('D-pad',moving?'Move':'Choose')+ctrl('A',moving?'Place':'Pick up')+ctrl('B',moving?'Cancel move':'Done');
  button.focus({preventScroll:true});
  button.scrollIntoView({block:'nearest',inline:'nearest',behavior:'instant'});
 }
 function moveTo(index){
  const {items,grid}=edit,from=edit.index;
  if(index===from)return;
  if(edit.origin>=0){
   items.splice(index,0,items.splice(from,1)[0]);
   const item=grid.children[from];
   grid.insertBefore(item,grid.children[index+(from<index?1:0)]||null);
  }
  highlight(index);
 }
 function commit(){
  const ids=edit.items.map(g=>g.id);
  if(tab==='Home'){
   // Match Quick launch drag behavior and retain disconnected and hidden pins.
   const represented=new Set(edit.items.flatMap(g=>family(g)?.map(d=>d.g.id)||[g.id]));
   P.dock=[...ids,...P.dock.filter(id=>P.hidden.includes(id)||!represented.has(id))];
  }else{
   // Reordering a filtered library replaces only the matching slots.
   const key=P.layout+P.cols;
   const ordered=edit.items.flatMap(g=>visibleDiscs(g)?.map(d=>d.g.id)||[g.id]);
   const matched=new Set(ordered);
   const old=[...new Set([...(P.orders[key]||[]),...G.filter(g=>g.online).map(g=>g.id),...G.map(g=>g.id)])];
   let n=0;
   P.orders[key]=old.map(id=>matched.has(id)?ordered[n++]:id);
   P.sort='Default';
  }
  save();
 }
 function validEditor(){
  if(!edit||modal!=='arrange')return false;
  if(edit.owner===P.id&&edit.source===G)return true;
  edit=null;close();render();toast('Library updated. Open Edit order again.');
  return false;
 }
 function toggleMove(id){
  if(!validEditor())return;
  const index=edit.items.findIndex(g=>g.id===id);
  if(index<0)return;
  if(edit.origin<0)edit.origin=index;
  else{
   moveTo(index);
   if(index!==edit.origin)commit();
   edit.origin=-1;
  }
  highlight(index);
 }
 function cancelOrExit(){
  if(!validEditor())return;
  if(edit.origin>=0){
   moveTo(edit.origin);
   edit.origin=-1;
   highlight(edit.index);
   return;
  }
  close();
  focusId=edit.items[edit.index].id;
  if(tab==='Library'&&P.layout==='Pages')page=Math.floor(edit.index/(columns()*P.rows));
  if(tab==='Home'){
   resumeFocus=false;lastPlatform='';
   if(classicMode())classicIndex=edit.index;
  }
  edit=null;
  render();
  if(lastPad)document.activeElement?.scrollIntoView({block:'nearest',inline:'nearest',behavior:'instant'});
 }
 function control(k){
  if(modal!=='arrange')return false;
  if(!validEditor())return true;
  if(k==='b')cancelOrExit();
  else if(k==='a'){
   const el=document.activeElement;
   if(el?.matches('button')&&dialog.contains(el))el.click();
   else toggleMove(edit.items[edit.index].id);
  }else if(['left','right','up','down'].includes(k)){
   const cols=getComputedStyle(edit.grid).gridTemplateColumns.split(' ').length;
   const delta={left:-1,right:1,up:-cols,down:cols}[k];
   moveTo(Math.max(0,Math.min(edit.items.length-1,edit.index+delta)));
  }
  return true;
 }
 function handle(a,v){
  switch(a){
   case 'display-preset':changePreset(v);break;
   case 'display-group':P.groupDiscs=P.groupDiscs===false;refreshSettings('[data-a="display-group"]');break;
   case 'display-order':startEdit();break;
   case 'display-move':toggleMove(v);break;
   case 'display-discs':chooseDisc(v,true);break;
   case 'display-info':details(v);stepBack=()=>chooseDisc(v);break;
   case 'display-start':{
    const g=byID[v];
    if(!g||!active[v]&&(!g.online||!extraTools.handler(g)))details(v);
    else act('play',v);
    break;
   }
   case 'game':
    if(!visibleDiscs(byID[v]))return false;
    focusId=v;chooseDisc(v);break;
   default:return false;
  }
  return true;
 }
 return {columns,appearance,smart,automatic,match,group,label,badge,caption,discButton,quick:quickRow,editButton,handle,control};
})();
