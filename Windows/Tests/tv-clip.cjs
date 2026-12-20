// Append only to the disposable TV test page. This clip has no audio track.
document.addEventListener('DOMContentLoaded',()=>setTimeout(()=>{
 const c=document.createElement('canvas'),v=document.createElement('video');
 c.width=320;c.height=180;
 const g=c.getContext('2d');
 setInterval(()=>{g.fillStyle='#153857';g.fillRect(0,0,320,180);g.fillStyle='white';g.fillText(performance.now(),12,90)},50);
 document.querySelector('#vibe-tv').hidden=true;
 v.muted=true;v.style='position:fixed;inset:0;width:100%;height:100%;z-index:999999';
 document.querySelector('#root').appendChild(v);
 v.srcObject=c.captureStream(20);v.play()
},2500));
