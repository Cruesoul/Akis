let enabled = false, excluded=true;
const sessionKey="session."+location.origin;
let sessionFile=false;
chrome.storage.local.get(sessionKey).then(state=>{sessionFile=!!state[sessionKey];});
const siteKey="exclude."+location.hostname;
chrome.storage.local.get(siteKey).then(state=>{excluded=!!state[siteKey];});
chrome.storage.local.get("capture").then(state => { enabled = state.capture !== false; });
chrome.storage.onChanged.addListener((changes, area) => {
  if(area==="local" && changes[sessionKey])sessionFile=!!changes[sessionKey].newValue;
  if (area === "local" && changes[siteKey]) excluded=!!changes[siteKey].newValue;
  if (area === "local" && changes.capture) enabled = changes.capture.newValue !== false;
});
document.addEventListener("click", async event => {
  if (excluded || !enabled || !event.isTrusted || event.defaultPrevented || event.button !== 0 ||
      event.ctrlKey || event.shiftKey || event.altKey || event.metaKey || chrome.extension.inIncognitoContext) return;
  const link = event.composedPath().find(node => node instanceof HTMLAnchorElement);
  if (!link || !/^https?:\/\//i.test(link.href)) return;
  const url = new URL(link.href);
  const session=sessionFile && location.protocol==="https:" && url.origin===location.origin && window===window.top;
  if(sessionFile && !session)return;
  if(session && (link.hasAttribute("download") || /\.(?:zip|7z|rar|msi|exe|iso|pdf|mp[34]|webm|mkv|docx?|xlsx?|gz|tar|png|jpe?g)$/i.test(url.pathname))){
    event.preventDefault();event.stopImmediatePropagation();
    try{await saveSessionFile(url,link.download);}catch{link.click();}
    return;
  }
  if(sessionFile)return;
  if (!link.hasAttribute("download") && !/\.(msi|exe|zip|7z|rar|iso|tar|gz|xz|deb|rpm)$/i.test(url.pathname)) return;
  event.preventDefault();
  event.stopImmediatePropagation();
  try {
    const result = await chrome.runtime.sendMessage({action:"link",url:url.href,name:link.download || ""});
    if (result?.ok) return;
  } catch {}
  link.click();
}, true);

chrome.runtime.onMessage.addListener((msg,sender,respond)=>{
  if(msg.action!=="session-download" || sender.url!==chrome.runtime.getURL("popup.html") || chrome.extension.inIncognitoContext)return;
  const run=async()=>{
    const url=new URL(msg.url);
    if(window!==window.top || location.protocol!=="https:" || url.origin!==location.origin ||
        url.username || url.password || !(await chrome.storage.local.get(sessionKey))[sessionKey])
      throw Error("Bu site için oturumlu indirmeyi etkinleştirin.");
    await saveSessionFile(url,"");
  };
  run().then(()=>respond({ok:true}),e=>respond({ok:false,error:e.message}));
  return true;
});

async function saveSessionFile(url,suggested){
  const response=await fetch(url,{credentials:"same-origin",mode:"same-origin"});
  if(!response.ok || response.status!==200 || !response.body || /text\/html|application\/xhtml\+xml/i.test(response.headers.get("content-type")||"")){
    await response.body?.cancel();throw Error("Dosya alınamadı");
  }
  const header=response.headers.get("content-length");
  const expectedBytes=header && !response.headers.has("content-encoding")?Number(header):-1;
  const disposition=response.headers.get("content-disposition")||"";
  const encoded=disposition.match(/filename\*=UTF-8''([^;]+)/i)?.[1];
  const name=suggested || (encoded && decodeURIComponent(encoded)) || disposition.match(/filename="([^"]+)"/i)?.[1] ||
    decodeURIComponent(url.pathname.split("/").pop()) || "indirme";
  const reader=response.body.getReader(),port=chrome.runtime.connect({name:"session-file"});
  let ack,fail,closed=false;
  port.onMessage.addListener(r=>r.ok?ack?.():fail?.(Error(r.error)));
  port.onDisconnect.addListener(()=>{closed=true;void chrome.runtime.lastError;fail?.(Error("Akış bağlantısı kapandı"));});
  const send=m=>new Promise((resolve,reject)=>{
    if(closed)return reject(Error("Akış bağlantısı kapandı"));
    ack=resolve;fail=reject;port.postMessage(m);
  });
  try{
    await send({action:"sessionFile",url:url.href,name,expectedBytes});
    while(true){
      const {value,done}=await reader.read();if(done)break;
      for(let i=0;i<value.length;i+=49152){
        const block=value.subarray(i,i+49152);
        let binary="";
        for(let pos=0;pos<block.length;pos+=8192)binary+=String.fromCharCode(...block.subarray(pos,pos+8192));
        await send({action:"chunk",data:btoa(binary)});
      }
    }
    await send({action:"finish"});
  }finally{port.disconnect();await reader.cancel();}
}
