// The TV sidebar and its draft editor share one ordered list. A direct service
// launch may temporarily reveal a hidden section without changing the list.
options=>{
 'use strict';
 const {tv,make,svg,icon,initial,saveUrl,choose,search,desktop,gridFocus,changed}=options;
 const nav=tv.querySelector('nav'),editor=tv.querySelector('.vt-editor'),main=tv.querySelector('.vt-main');
 const base=['Following','Live','All','YouTube','Twitch','Kick','Later','History'];
 const names={Live:'Live now',All:'All sources',Later:'Watch later'};
 const icons={
  Following:'<rect x="3" y="7" width="18" height="14" rx="3"/><path d="M6 3h12"/><path fill="currentColor" stroke="none" d="M10 10l6 4-6 4z"/>',
  All:'<path d="M3 10l9-7 9 7v9a2 2 0 0 1-2 2h-5v-8h-4v8H5a2 2 0 0 1-2-2z"/>',
  Live:'<circle cx="12" cy="12" r="2" fill="currentColor"/><path d="M8 7a6.5 6.5 0 0 0 0 10M16 7a6.5 6.5 0 0 1 0 10M5 4a10.5 10.5 0 0 0 0 16M19 4a10.5 10.5 0 0 1 0 16"/>',
  YouTube:'<path fill="currentColor" fill-rule="evenodd" stroke="none" d="M2 6Q3 4 12 4T22 6Q23 7 23 12T22 18Q21 20 12 20T2 18Q1 17 1 12T2 6M10 8v8l7-4z"/>',
  Twitch:'<path d="M5 3h16v11l-5 5h-5l-4 3v-3H3V7z"/><path d="M11 8v5m5-5v5"/>',
  Kick:'<path fill="currentColor" stroke="none" d="M3 3h6v6h2V7h2V5h2V3h6v6h-2v2h-2v2h2v2h2v6h-6v-2h-2v-2h-2v-2H9v6H3z"/>',
  History:'<path d="M3 11a9 9 0 1 1 2 7M3 5v6h6m3-4v5l4 2"/>',
  Later:'<circle cx="12" cy="12" r="9"/><path d="M12 6v6l4 2"/>',
  plugin:'<rect x="2" y="4" width="20" height="14" rx="3"/><path d="M8 21h8M10 8l5 3-5 3z"/>',
  edit:'<path d="M4 6h3m4 0h9M4 12h9m4 0h3M4 18h3m4 0h9"/><circle cx="9" cy="6" r="2"/><circle cx="15" cy="12" r="2"/><circle cx="9" cy="18" r="2"/>',
  up:'<path d="M5 11l7-7 7 7m-7-7v16"/>',down:'<path d="M5 13l7 7 7-7m-7 7V4"/>',
  check:'<path d="M4 12l5 5 11-11"/>',star:'<path d="M12 2l3 6.5 7 1-5 5 1 7-6-3.5-6 3.5 1-7-5-5 7-1z"/>'
 };
 const label=id=>names[id]||(id.startsWith('p_')?'Grayjay':id);
 const glyph=id=>icon[id]||svg(icons[id]||icons.plugin);
 let available=base,layout=initial,draft=null,active='',saving=false,held=null,origin='';
 const normalize=raw=>{
  const order=[...new Set([...(raw?.order||[]),...available])].filter(k=>available.includes(k));
  let hidden=order.filter(k=>raw?.hidden?.includes(k));
  if(hidden.length===order.length)hidden=[];
  const visible=order.filter(k=>!hidden.includes(k));
  return {order,hidden,start:visible.includes(raw?.start)?raw.start:visible[0]}
 };
 // Resolve third-party IDs only once the enabled plugins have arrived.
 const start=()=>layout.start||'Following';
 const current=()=>nav.querySelector('[aria-pressed=true]');
 const button=(name,cls,fn,key)=>{
  const b=make('button',cls);b.type='button';b.setAttribute('aria-label',name);
  if(key)b.innerHTML=glyph(key);
  if(name)b.append(make('span','vt-label',name));
  b.onclick=fn;return b
 };
 const brand=make('div','vt-brand');
 brand.innerHTML='<img alt="" src="/web/grayjay.png"><span class="vt-label">Grayjay</span>';
 const list=make('div','vt-links');
 const edit=button('Edit sections','vt-tab',()=>open(active),'edit');
 const settings=button('Grayjay menu','vt-tab',desktop,'more');
 const lookup=button('Search','vt-tab',search,'search');
 nav.append(brand,lookup,list,make('span','vt-hint','Hold A on a section to edit'),edit,settings);
 nav.onpointermove=e=>{if(e.movementX||e.movementY)nav.classList.add('vt-open')};
 nav.onpointerleave=()=>nav.classList.remove('vt-open');
 nav.onclick=()=>nav.classList.remove('vt-open');
 window.addEventListener('keydown',()=>nav.classList.remove('vt-open'),true);
 function focus(b){
  if(!b)return;
  b.focus({preventScroll:true});
  b.scrollIntoView({block:'nearest',inline:'nearest'})
 }
 function draw(){
  const before=document.activeElement,old=list.contains(before)?before.dataset.tab:null;
  const ids=(layout.order||base).filter(k=>!layout.hidden?.includes(k)||k===active);
  if(!ids.includes(active))ids.push(active);
  list.replaceChildren(...ids.map(id=>{
   const b=button(label(id),'vt-tab',()=>choose(id),id);
   b.dataset.tab=id;b.setAttribute('aria-pressed',String(id===active));
   b.title=label(id)+' · Hold A or right-click to edit';
   b.oncontextmenu=e=>{e.preventDefault();open(id)};
   b.onpointerdown=e=>{if(!e.button)hold(b,'pointer')};
   b.onpointerleave=()=>{if(held?.kind==='pointer')cancelHold()};
   return b
  }));
  if(old)focus([...list.children].find(b=>b.dataset.tab===old)||current());
  else current()?.scrollIntoView({block:'nearest'})
 }
 function select(id){
  if(active===id)return;
  active=id;draw()
 }
 function sources(plugins){
  const extra=[];
  for(const s of plugins){
   if(!/^[\w-]{1,64}$/.test(s.id)||!s.name)continue;
   const id='p_'+s.id;
   names[id]=String(s.name);
   if(!extra.includes(id)&&extra.length<64-base.length)extra.push(id)
  }
  const next=base.concat(extra);
  const same=next.length===available.length&&next.every((id,i)=>available[i]===id)&&
   layout.order?.every(id=>next.includes(id));
  available=next;
  layout=normalize(layout);
  if(!draft&&!same)draw()
 }
 function cancelHold(){clearTimeout(held?.timer);held=null}
 function hold(b,kind){
  cancelHold();
  const timer=setTimeout(()=>{
   held=null;
   if(!b.isConnected||tv.hidden||draft||kind!=='pointer'&&b!==document.activeElement)return;
   open(b.dataset.tab)
  },550);
  held={kind,b,timer}
 }
 window.addEventListener('blur',cancelHold);
 window.addEventListener('pointerup',()=>{if(held?.kind==='pointer')cancelHold()},true);
 window.addEventListener('pointercancel',cancelHold,true);
 window.addEventListener('keyup',e=>{
  if(held?.kind!==e.key)return;
  const b=held.b;cancelHold();
  e.preventDefault();e.stopImmediatePropagation();
  if(b===document.activeElement&&!tv.hidden&&!draft)b.click()
 },true);
 function navigate(e,key,el){
  if(!nav.contains(el))return false;
  const buttons=[...nav.querySelectorAll('button')],index=buttons.indexOf(el);
  if(['ArrowDown','ArrowUp','Home','End'].includes(key)){
   const to=key==='Home'?0:key==='End'?buttons.length-1:index+(key==='ArrowUp'?-1:1);
   focus(buttons[to]);return true
  }
  if(key==='ArrowRight'){
   if(el.dataset.tab&&el!==current())choose(el.dataset.tab);
   else gridFocus();
   return true
  }
  if(el.dataset.tab&&(e.key==='Enter'||key===' ')){
   if(!e.repeat)hold(el,e.key);
   return true
  }
  if(el.dataset.tab&&(key==='ContextMenu'||key==='F8')){
   if(!e.repeat)open(el.dataset.tab);
   return true
  }
  return key==='ArrowLeft'
 }
 editor.innerHTML='<div class="vt-editor-head"><h1 id="vt-editor-title">Edit sections</h1><p>Choose what appears in the menu and where Grayjay opens.</p></div><div class="vt-rows"></div><div class="vt-editor-foot"></div>';
 const rows=editor.querySelector('.vt-rows'),foot=editor.querySelector('.vt-editor-foot'),status=make('span','vt-status');
 status.setAttribute('role','status');
 const reset=button('Reset to defaults','vt-action',()=>{draft=normalize({});render('Following',0)});
 const cancel=button('Cancel','vt-action',()=>close(false)),save=button('Save','vt-action vt-save',commit);
 foot.append(reset,status,cancel,save);
 function open(id){
  if(draft)return;
  cancelHold();origin=id;draft=normalize(layout);
  main.inert=nav.inert=true;editor.hidden=false;status.textContent='';
  render(id,0)
 }
 function render(id,col){
  const {order,hidden,start}=draft;
  const scroll=rows.scrollTop;
  rows.replaceChildren(...order.map((key,i)=>{
   const row=make('div','vt-row'),name=make('span','vt-name'),shown=!hidden.includes(key);
   name.innerHTML=glyph(key);name.append(make('span','',label(key)));
   row.dataset.id=key;row.classList.toggle('vt-off',!shown);row.append(name);
   function action(text,title,ic,pressed,disabled,fn){
    const b=button(text,'vt-action',()=>{if(!saving&&!disabled){fn();render(key,Array.from(row.children).indexOf(b)-1)}},ic);
    b.setAttribute('aria-label',title);b.title=title;
    if(pressed!=null)b.setAttribute('aria-pressed',String(pressed));
    if(disabled)b.setAttribute('aria-disabled','true');
    row.append(b)
   }
   action(shown?'Shown':'Hidden',(shown?'Hide ':'Show ')+label(key),shown?'check':'',shown,shown&&order.length-hidden.length===1,()=>{
    draft.hidden=shown?[...hidden,key]:hidden.filter(k=>k!==key);
    if(start===key)draft.start=order.find(k=>!draft.hidden.includes(k))
   });
   action(start===key?'Opens first':'Start here','Start on '+label(key),'star',start===key,false,()=>{
    draft.start=key;draft.hidden=hidden.filter(k=>k!==key)
   });
   for(const offset of [-1,1]){
    const direction=offset===1?'down':'up';
    action('','Move '+label(key)+' '+direction,direction,null,!order[i+offset],()=>{
     [order[i],order[i+offset]]=[order[i+offset],order[i]]
    })
   }
   return row
  }));
  rows.scrollTop=scroll;
  focus(rows.children[Math.max(0,order.indexOf(id))].querySelectorAll('button')[col])
 }
 function close(apply){
  if(saving||!draft)return;
  const prior=start();
  if(apply)layout=normalize(draft);
  draft=null;editor.hidden=true;nav.inert=main.inert=false;
  if(apply&&(layout.hidden.includes(active)||prior!==start())){choose(start());draw();return}
  draw();focus([...list.children].find(b=>b.dataset.tab===origin)||current());
  changed()
 }
 async function commit(){
  if(saving)return;
  saving=true;status.textContent='Saving…';editor.inert=true;
  try{
   const value=draft.start+'|'+draft.order.map(id=>(draft.hidden.includes(id)?'-':'')+id).join(',');
   const r=await fetch(saveUrl,{cache:'no-store',headers:{'X-Vibe-Sections':value},signal:AbortSignal.timeout(4500)});
   if(!r.ok||!(await r.json()).saved)throw Error();
   saving=false;editor.inert=false;close(true)
  }catch{
   saving=false;editor.inert=false;status.textContent='Couldn’t save. Try again.';save.focus()
  }
 }
 function editorKey(e,key,el){
  if(saving)return;
  if(key==='Escape'){close(false);return}
  if(key==='Enter'||key===' '){if(!e.repeat&&editor.contains(el))el.click();return}
  const actions=[...foot.querySelectorAll('button')],row=el?.closest('.vt-row');
  const buttons=row?[...row.querySelectorAll('button')]:actions,col=buttons.indexOf(el);
  const i=row?[...rows.children].indexOf(row):rows.childElementCount;
  if(key==='Tab'){
   const all=[...editor.querySelectorAll('button')];
   focus(all[(all.indexOf(el)+(e.shiftKey?-1:1)+all.length)%all.length]);return
  }
  if(key==='ArrowUp'||key==='ArrowDown'||key==='Home'||key==='End'){
   const next=key==='Home'?0:key==='End'?rows.childElementCount:i+(key==='ArrowUp'?-1:1);
   if(next===rows.childElementCount)focus(save);
   else if(rows.children[next])focus(rows.children[next].querySelectorAll('button')[row?col:0])
  }else if(key==='ArrowLeft'||key==='ArrowRight'){
   if(row&&key==='ArrowRight'&&col===buttons.length-1)focus(save);
   else focus(buttons[col+(key==='ArrowLeft'?-1:1)])
  }
 }
 return {select,sources,label,start,navigate,editorKey,editing:()=>!!draft,focus:()=>focus(current()||edit)}
}
