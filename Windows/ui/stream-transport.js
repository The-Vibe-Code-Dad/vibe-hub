// The command file is inside this unpacked extension. Web pages have no access
// to it. Reply only to the active tab of a dedicated app window.
chrome.runtime.onMessage.addListener((m,sender,reply)=>{
 if(m!=='transport'||sender.id!==chrome.runtime.id||!sender.tab?.active||sender.frameId!==0)return;
 fetch(chrome.runtime.getURL('transport.json'),{cache:'no-store'}).then(r=>r.json()).then(reply).catch(()=>reply(null));
 return true;
});
