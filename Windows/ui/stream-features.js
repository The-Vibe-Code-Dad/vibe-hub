// Website profiles and the built-in player share the same settings. Grayjay
// uses only the segment lookup and skip logic, with its own selected video.
(options=>{
 'use strict';
 if(window.top!==window||!['https:','http:'].includes(location.protocol))return;
 const host=location.hostname.toLowerCase();
 const site=domain=>host===domain||host.endsWith('.'+domain);
 const youtube=site('youtube.com'),twitch=site('twitch.tv');
 const root=()=>document.fullscreenElement||document.body;
 const addStyle=css=>{
  const style=document.createElement('style');style.textContent=css;
  (document.head||document.documentElement).appendChild(style)
 };
 function flash(message,undo){
  const target=root();if(!target)return;
  const box=document.createElement('div');
  if(options.tv)box.className='vt-segment';
  box.style.cssText='position:fixed;bottom:12%;right:4%;z-index:2147483647;background:#181829f5;border:1px solid #ffffff38;box-shadow:0 5px 20px #0005;border-radius:14px;padding:14px 20px;font:600 16px system-ui;color:white;display:flex;align-items:center;gap:18px';
  box.textContent=message;
  if(undo){
   const b=document.createElement('button');b.textContent='Undo';
   b.style.cssText='background:#ceb9ff;color:#16121c;font:600 15px system-ui;border-radius:20px;border:0;padding:8px 14px;cursor:pointer';
   b.onclick=()=>{box.remove();undo()};box.appendChild(b)
  }
  target.appendChild(box);setTimeout(()=>box.remove(),6000)
 }
 if(options.shorts&&youtube)addStyle('ytd-reel-shelf-renderer,ytd-rich-shelf-renderer[is-shorts],ytd-rich-section-renderer:has(ytm-shorts-lockup-view-model),ytd-rich-item-renderer:has(a[href^="/shorts/"]),ytd-video-renderer:has(a[href^="/shorts/"]),yt-lockup-view-model:has(a[href^="/shorts/"]),ytd-guide-entry-renderer:has(a[href^="/shorts"]),ytd-mini-guide-entry-renderer:has(a[href^="/shorts"]),ytm-shorts-lockup-view-model,ytm-shorts-lockup-view-model-v2{display:none!important}');
 if(options.clean&&youtube)addStyle('.ytp-ce-element,.ytp-pause-overlay,.ytp-endscreen-content,.ytp-cards-teaser,.ytp-cards-button,.ytp-suggestion-set,.ytp-videowall-still{display:none!important}');
 if(options.clean&&twitch)addStyle('[data-a-target="player-overlay-extension"],.video-player__overlay .extensions-dock,.extensions-video-overlay-size-container{display:none!important}');
 if(options.dim&&youtube)addStyle('ytd-watch-flexy:not([fullscreen]) #secondary, ytd-watch-flexy #comments{display:none!important} ytd-watch-flexy #primary{max-width:100%!important}');
 if(options.dim&&twitch)addStyle('.right-column,[data-a-target="right-column-chat-bar"]{display:none!important}');
 if(options.skipIntro){
  const selectors=site('netflix.com')?'button[data-uia="player-skip-intro"],button[data-uia="player-skip-recap"]':
   site('primevideo.com')||site('amazon.com')?'.atvwebplayersdk-skipelement-button':
   site('disneyplus.com')?'button.skip__button,button[data-testid="skip-intro"]':'';
  if(selectors){
   const seen=new WeakMap();
   setInterval(()=>{
    const el=[...document.querySelectorAll(selectors)].find(b=>!b.disabled&&b.getClientRects().length&&getComputedStyle(b).visibility!=='hidden');
    if(!el||Date.now()-(seen.get(el)||0)<8000)return;
    if(site('primevideo.com')||site('amazon.com')){
     if(!/skip\s+(intro|recap)/i.test(el.textContent+' '+el.getAttribute('aria-label')))return;
    }
    seen.set(el,Date.now());el.click()
   },900)
  }
 }
 if(options.autoNext&&youtube){
  let lastToggle=0;
  setInterval(()=>{
   const b=document.querySelector('.ytp-autonav-toggle-button[aria-checked="true"],.ytp-autonav-toggle-button[aria-pressed="true"],.ytp-autonav-toggle-button-container[aria-checked="true"]');
   if(b&&Date.now()-lastToggle>3000){lastToggle=Date.now();(b.closest('button')||b).click()}
  },1500);
 }
 if(!options.tv&&(!youtube||!options.sponsor||location.protocol!=='https:'))return;
 const categories=new Set(['sponsor','intro','outro','selfpromo']);
 function videoId(){
  const link=options.tv?options.tv():location.href;
  if(!link)return '';
  const u=new URL(link);
  if(u.protocol!=='https:'||!/(^|\.)youtube\.com$|^youtu\.be$/i.test(u.hostname))return '';
  const id=u.hostname==='youtu.be'?u.pathname.slice(1):u.pathname==='/watch'?u.searchParams.get('v'):u.pathname.match(/^\/(?:shorts|embed|live)\/([\w-]{11})/)?.[1];
  return /^[\w-]{11}$/.test(id||'')?id:''
 }
 let active='',segments=[],ignore=new Set(),next=0,failed=false;
 function receive(id,items){
  if(!id||id!==videoId())return;
  if(active!==id){active=id;ignore=new Set();failed=false;segments=[]}
  if(!Array.isArray(items)){
   if(!failed)flash('SponsorBlock unavailable · retrying later');
   failed=true;next=Date.now()+60000;return
  }
  failed=false;
  const data=items.find(row=>row?.videoID===id);
  segments=Array.isArray(data?.segments)?data.segments.filter(s=>s?.actionType==='skip'&&categories.has(s.category)&&
   Array.isArray(s.segment)&&s.segment.length===2&&s.segment.every(Number.isFinite)&&s.segment[0]>=0&&s.segment[1]>s.segment[0]):[];
 }
 // Built-in hosts supply parsed JSON for this video only. No native API is exposed.
 if(options.native)window.__vibeSegments=receive;
 async function refresh(id){
  next=Date.now()+300000;
  try{
   const hash=new Uint8Array(await crypto.subtle.digest('SHA-256',new TextEncoder().encode(id)));
   const prefix=Array.from(hash.slice(0,2),x=>x.toString(16).padStart(2,'0')).join('');
   let rows;
   if(options.tv){
    if(id!==videoId())return;
    const result=await fetch('https://sponsor.ajay.app/api/skipSegments/'+prefix+'?category=sponsor&category=intro&category=outro&category=selfpromo',
      {credentials:'omit',redirect:'error',referrerPolicy:'no-referrer',signal:AbortSignal.timeout(9500)});
    const body=result.ok?await result.text():'';
    rows=result.status===404?[]:body&&body.length<=2000000?JSON.parse(body):null
   }else rows=await chrome.runtime.sendMessage({prefix});
   receive(id,rows)
  }catch{receive(id,null)}
 }
 setInterval(()=>{
  const id=videoId();
  if(id!==active){active=id;next=0;ignore=new Set();failed=false;segments=[]}
  if(!id)return;
  if(!options.native&&Date.now()>=next)refresh(id);
  const v=options.tv?document.querySelector('#root video[data-vibe-frame]')||document.querySelector('#root video'):document.querySelector('video.html5-main-video')||document.querySelector('video');
  if(!v||v.paused||v.seeking||!Number.isFinite(v.duration)||document.querySelector('.ad-showing,.ad-interrupting'))return;
  for(const s of segments){
   if(s.category!=='sponsor'&&!options.chapters)continue;
   const [a,b]=s.segment,token=a+'-'+b;
   if(ignore.has(token)||b>v.duration+1||v.currentTime<a||v.currentTime>=b-.08)continue;
   if(s.videoDuration&&Math.abs(v.duration-s.videoDuration)>Math.max(4,v.duration*.025))continue;
   const from=v.currentTime;v.currentTime=Math.min(b,v.duration);
   flash('SponsorBlock · skipped '+s.category,()=>{if(active===id){ignore.add(token);v.currentTime=from}});
   break
  }
 },350);
})
