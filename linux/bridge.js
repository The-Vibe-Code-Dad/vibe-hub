// Local WebKitGTK bridge. No listening socket or remote navigation.
'use strict';
const receiver = new EventTarget();
globalThis.chrome = {webview: {
  addEventListener: (...args) => receiver.addEventListener(...args),
  postMessage: msg => window.webkit.messageHandlers.vibe.postMessage(JSON.stringify(msg))
}};
globalThis.deliver = data => receiver.dispatchEvent(new MessageEvent('message', {data}));
if (!globalThis.crypto.randomUUID) globalThis.crypto.randomUUID = () =>
    [...globalThis.crypto.getRandomValues(new Uint8Array(16))].map(n=>n.toString(16).padStart(2,'0')).join('');
globalThis.vibeType = key => {
  const field = document.activeElement;
  if (!field.matches('input:not([type=checkbox]):not([type=range]),textarea')) return;
  if (key==='Enter' && !field.matches('textarea')) {
    field.dispatchEvent(new KeyboardEvent('keydown',{key:'Enter',bubbles:true}));
    api('dismiss');
  } else if (key==='Backspace') document.execCommand('delete');
  else document.execCommand('insertText',false,key==='Space'?' ':key==='Enter'?'\n':key);
};
globalThis.checkEditor = () => {
  if(document.activeElement.matches('input:not([type=checkbox]):not([type=range]),textarea')) api('board');
};
document.addEventListener('DOMContentLoaded',()=>{
 if(location.pathname.endsWith('/pad.html') && window.wayland) {
   const button=document.createElement('button');
   button.className='primary'; button.textContent='Connect desktop';
   button.onclick=()=>api('portal');
   document.querySelector('header').insertBefore(button,document.querySelector('#hub'));
 }
});
