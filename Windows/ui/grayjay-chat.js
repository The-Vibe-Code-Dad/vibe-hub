// Local, read-only TV view of the live events Grayjay already produces.
// No site login, message posting, persistent log or handoff to the Hub.
(()=>{
 const root=document.documentElement;
 const el=(tag,cls,text='')=>{
  const e=document.createElement(tag);e.className=cls;e.textContent=text;return e
 };
 const shell=el('section','');shell.id='vt-chat';shell.setAttribute('aria-label','Stream chat');
 const launch=el('button','vt-open-chat','Chat'),hint=el('span','vt-view-key','View');
 launch.append(hint);launch.title='Show chat · View or C';
 const panel=el('aside','vt-chat-panel'),head=el('header',''),title=el('strong','','Live chat');
 const mode=el('button','vt-chat-mode'),close=el('button','vt-chat-close','×');
 close.setAttribute('aria-label','Hide chat');close.title='Hide chat · View or C';
 mode.title='Switch layout · D-pad right';
 const list=el('div','vt-chat-list'),empty=el('p','vt-empty'),bottom=el('button','vt-latest','Latest messages ↓');
 list.setAttribute('role','log');list.setAttribute('aria-label','Chat messages');
 head.append(title,mode,close);panel.append(head,list,empty,bottom);
 shell.append(launch,panel);document.body.append(shell);
 let item=null,open=false,overlay=false,visible=false,shownOnce=false,connected=false,failed=false;
 let socket,retry,fade,timeout,waiting=false,liveEdge=true;
 const emotes=new Map();
 const latest=()=>{liveEdge=true;list.scrollTop=list.scrollHeight;bottom.hidden=true};
 const syncScroll=()=>{liveEdge=list.scrollHeight-list.clientHeight-list.scrollTop<36;bottom.hidden=liveEdge};
 function draw(){
  const active=visible&&open;
  panel.hidden=!active;
  if(!visible||open)launch.hidden=true;
  if(active)root.dataset.vtChat=overlay?'overlay':'side';
  else delete root.dataset.vtChat;
  mode.textContent=overlay?'Side panel':'Overlay';
  mode.setAttribute('aria-label',overlay?'Show chat beside video':'Overlay chat on video');
  empty.hidden=list.childElementCount>0;
  empty.textContent=failed?'Chat is unavailable for this stream.':!connected?'Connecting to chat…':
   waiting?'Waiting for messages…':'No messages yet. Some sources don’t provide live chat.';
  if(active&&liveEdge)latest()
 }
 function resetMessages(){
  list.replaceChildren();emotes.clear();failed=false;waiting=true;liveEdge=true;
  clearTimeout(timeout);timeout=setTimeout(()=>{waiting=false;draw()},13000);
  draw()
 }
 function paintEmote(node){
  const src=emotes.get(node.dataset.emote);
  if(!src)return;
  const img=el('img','');
  img.alt=node.textContent;img.referrerPolicy='no-referrer';img.loading='lazy';
  img.onerror=()=>img.replaceWith(img.alt);
  img.src=src;node.replaceWith(img)
 }
 function appendMessage(row,message){
  // Grayjay sends a per-stream emote dictionary, sometimes after the text.
  for(const bit of message.split(/(__[^_\s][^\s]{0,98}?__)/g)){
   if(!bit.startsWith('__')||!bit.endsWith('__')){row.append(bit);continue}
   const id=bit.slice(2,-2);
   if(!emotes.has(id)&&!/^emoji_\d+$/.test(id)){row.append(bit);continue}
   const marker=el('span','',/^emoji_\d+$/.test(id)?'[emote]':id);
   marker.dataset.emote=id;row.append(marker);paintEmote(marker)
  }
 }
 function receive(e){
  if(socket!==e.target||!item||typeof e.data!=='string'||e.data.length>2097152)return;
  let packet;
  try{packet=JSON.parse(e.data)}catch{return}
  if(packet?.type==='LiveEventsClear'){resetMessages();return}
  if(packet?.type!=='LiveEvents'||!Array.isArray(packet.payload))return;
  for(const event of packet.payload){
   if(event?.type!==4||!event.emojis)continue;
   for(const [name,src] of Object.entries(event.emojis)){
    if(emotes.size>=4096)break;
    if(typeof src==='string'&&src.length<=2048&&/^https:\/\/[a-z0-9.-]+\//i.test(src))emotes.set(name,src)
   }
   list.querySelectorAll('[data-emote]').forEach(paintEmote)
  }
  const additions=document.createDocumentFragment();
  for(const m of packet.payload.slice(-120)){
   if(!m||![1,5].includes(m.type)||typeof m.message!=='string'||!m.message.trim())continue;
   if(m.name==='SYSTEM'&&/failed|exception|error/i.test(m.message)){failed=true;continue}
   const row=el('p',m.type===5?'vt-donation':'');
   const name=typeof m.name==='string'?m.name.slice(0,80):'';
   if(name){
    const author=el('b','',name);
    if(/^#[0-9a-f]{6}$/i.test(m.colorName))author.style.color='color-mix(in srgb,'+m.colorName+' 54%,white)';
    row.append(author,' ')
   }
   appendMessage(row,m.message.trim().slice(0,1500));
   additions.append(row)
  }
  list.append(additions);
  while(list.childElementCount>120)list.firstElementChild.remove();
  draw()
 }
 function connect(){
  if(!item||socket||!location.port||!['localhost','127.0.0.1'].includes(location.hostname))return;
  const current=socket=new WebSocket('ws://127.0.0.1:'+location.port+'/ws');
  current.onopen=()=>{if(socket===current){connected=true;draw()}};
  current.onmessage=receive;
  current.onclose=()=>{
   if(socket!==current)return;
   connected=false;socket=null;draw();retry=setTimeout(connect,3500)
  }
 }
 function stop(){
  clearTimeout(retry);clearTimeout(fade);clearTimeout(timeout);
  const old=socket;socket=null;old?.close();
  item=null;visible=open=shownOnce=connected=failed=false;
  list.replaceChildren();emotes.clear();launch.hidden=panel.hidden=bottom.hidden=true;
  delete root.dataset.vtChat
 }
 function begin(video,preferOverlay){
  stop();item=video;overlay=preferOverlay;
  title.textContent=video.isLive?'Live chat':'Chat';
  resetMessages();
  if(video.isLive||video.isVOD)connect()
 }
 function peek(){
  if(!visible||open||!item)return;
  if(!item.isLive&&!item.isVOD&&!list.childElementCount)return;
  launch.hidden=false;clearTimeout(fade);
  fade=setTimeout(()=>{launch.hidden=true},3500)
 }
 function show(allow){
  if(visible===allow)return;
  visible=allow;draw();
  if(visible&&!shownOnce){peek();shownOnce=true}
 }
 function toggle(){
  if(!visible||!item)return;
  open=!open;
  if(open){connect();liveEdge=true}
  draw()
 }
 function layout(){overlay=!overlay;draw()}
 launch.onclick=close.onclick=toggle;mode.onclick=layout;bottom.onclick=latest;
 list.onscroll=syncScroll;
 window.addEventListener('pointermove',e=>{if(e.movementX||e.movementY)peek()},{passive:true});
 window.addEventListener('pagehide',stop);
 function key(e){
  if(!visible)return false;
  if(['F8','c','C'].includes(e.key)){if(!e.repeat)toggle();return true}
  if(!open)return false;
  if(e.key==='ArrowRight'){if(!e.repeat)layout();return true}
  if(e.key==='End'){latest();return true}
  if(e.key==='ArrowUp'||e.key==='ArrowDown'){
   list.scrollTop+=(e.key==='ArrowUp'?-1:1)*list.clientHeight*.54;syncScroll();return true
  }
  return false
 }
 stop();
 return {begin,stop,show,key,prefer(value){overlay=value;draw()}}
})
