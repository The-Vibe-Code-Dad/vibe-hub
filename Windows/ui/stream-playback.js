// One status flag in the title of the dedicated player. No page contents,
// addresses or playback history are sent to a server or to the library.
(()=>{
 const stamp=/^\[(Vibe playing|Vibe idle|Vibe paused)\] /;
 function update(){
  const videos=[...document.querySelectorAll('video')].filter(v=>v.videoWidth>0&&v.getBoundingClientRect().width>70);
  const state=videos.some(v=>!v.ended&&!v.paused&&v.readyState>=2)?'playing':
   videos.some(v=>!v.ended&&v.paused)?'paused':'idle';
  const title='[Vibe '+state+'] '+document.title.replace(stamp,'');
  if(title!==document.title)document.title=title;
 }
 for(const k of ['playing','pause','ended','emptied','loadedmetadata'])document.addEventListener(k,update,true);
 // No browser-wide shortcuts. Consume each short-lived local request once.
 let last='',busy=false;
 if(compact)setInterval(async()=>{
  if(busy||!document.querySelector('video')&&!document.documentElement.hasAttribute('data-vibe-pip'))return;
  busy=true;
  try{
   const m=await chrome.runtime.sendMessage('transport');
   const list=[...document.querySelectorAll('video')].filter(v=>v.videoWidth&&v.getBoundingClientRect().width>70);
   const video=list.find(v=>!v.paused&&!v.ended)||list.find(v=>!v.ended);
   showPicture(m?.pip===true,video);
   if(!m?.key||m.key===last||m.time<performance.timeOrigin||Math.abs(Date.now()-m.time)>2600)return;
   last=m.key;
   if(!video)return;
   if(m.action==='pause'||m.action==='toggle'&&!video.paused)video.pause();
   else if(m.action==='play'||m.action==='toggle')await video.play();
   update();
  }catch{}finally{busy=false}
 },300);
 update();setInterval(update,750);
})();
