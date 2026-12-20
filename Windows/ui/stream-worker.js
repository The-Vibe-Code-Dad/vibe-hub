// MV3 worker, installed into a dedicated media profile only.
// The page cannot supply a URL or ask for arbitrary network operations.
chrome.runtime.onMessage.addListener((msg,sender,reply)=>{
 if(sender.id!==chrome.runtime.id||!/^https:\/\/(?:[a-z0-9-]+\.)*youtube\.com\//i.test(sender.url||'')||
    !/^[a-f0-9]{4}$/.test(msg?.prefix)||msg.prefix.length!==4)return;
 const url='https://sponsor.ajay.app/api/skipSegments/'+msg.prefix+'?category=sponsor&category=intro&category=outro&category=selfpromo';
 fetch(url,{credentials:'omit',redirect:'error',referrerPolicy:'no-referrer',cache:'no-store',signal:AbortSignal.timeout(9000)})
  .then(async res=>{
   if(res.status===404)return [];
   if(!res.ok||Number(res.headers.get('Content-Length'))>2000000)return null;
   const body=await res.text();return body.length<=2000000?JSON.parse(body):null
  }).then(rows=>reply(Array.isArray(rows)?rows:null)).catch(()=>reply(null));
 return true
});
