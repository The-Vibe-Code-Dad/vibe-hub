// Apply only to a nominated player's current document. Keep the original
// video element, audio, playback position and normal layout intact.
((enabled,video,blank=false)=>{
 const html=document.documentElement;
 const on=enabled&&(!!video||blank);
 if(!on&&!html.hasAttribute('data-vibe-pip'))return;
 const prev=document.querySelector('video[data-vibe-frame]');
 if(prev&&(!on||prev!==video))prev.removeAttribute('data-vibe-frame');
 if(on&&!document.getElementById('vibe-picture-style')){
  const sheet=document.createElement('style');sheet.id='vibe-picture-style';
  sheet.textContent=`
   html[data-vibe-pip],html[data-vibe-pip] body {
    margin:0!important;padding:0!important;background:#000!important;overflow:hidden!important;
    width:100vw!important;height:100vh!important;cursor:none!important
   }
   html[data-vibe-pip] body,html[data-vibe-pip] body *:not(video[data-vibe-frame]),
   html[data-vibe-pip] body *::before,html[data-vibe-pip] body *::after,
   html[data-vibe-pip] body::before,html[data-vibe-pip] body::after {
    visibility:hidden!important;pointer-events:none!important
   }
   html[data-vibe-pip] :has(video[data-vibe-frame]) {
    transform:none!important;translate:none!important;scale:none!important;rotate:none!important;
    contain:none!important;container-type:normal!important;content-visibility:visible!important;
    filter:none!important;backdrop-filter:none!important;perspective:none!important;will-change:auto!important;
    opacity:1!important;clip:auto!important;clip-path:none!important;mask:none!important;
    overflow:visible!important;transition:none!important;animation:none!important
   }
   html[data-vibe-pip] body video[data-vibe-frame] {
    display:block!important;visibility:visible!important;opacity:1!important;position:fixed!important;
    inset:0!important;width:100vw!important;height:100vh!important;min-width:0!important;min-height:0!important;
    max-width:none!important;max-height:none!important;box-sizing:border-box!important;z-index:2147483647!important;
    background:#000!important;object-fit:contain!important;object-position:center!important;
    margin:0!important;padding:0!important;border:0!important;border-radius:0!important;
    transform:none!important;clip-path:none!important;transition:none!important;animation:none!important;
    cursor:none!important;pointer-events:auto!important
   }
   html[data-vibe-pip] video[data-vibe-frame]::-webkit-media-controls {display:none!important}
  `;
  (document.head||html).appendChild(sheet)
 }
 if(on&&video&&video!==prev)video.setAttribute('data-vibe-frame','');
 html.toggleAttribute('data-vibe-pip',on)
})
