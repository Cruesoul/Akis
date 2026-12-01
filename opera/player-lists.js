// Observe playlists consumed by the reported film player, including its embedded frames.
(() => {
  const site = /(^|\.)hdfilmcehennemi\.nl$/i;
  if (![location.origin,...location.ancestorOrigins].some(origin => {
    try { return site.test(new URL(origin).hostname); } catch { return false; }
  })) return;
  const seen = new Map();
  function observe(url, value) {
    if (!/^https?:\/\//i.test(url) || url.length > 32768 || value == null) return;
    if (value instanceof ArrayBuffer) {
      if (value.byteLength > 1048576 || !new TextDecoder().decode(value.slice(0,32)).trimStart().startsWith("#EXTM3U")) return;
      value = new TextDecoder().decode(value);
    }
    if (typeof value !== "string" || value.length > 1048576 || !value.slice(0,32).trimStart().startsWith("#EXTM3U")) return;
    const lines = value.trimStart().split(/\r?\n/);
    const segment = lines.findIndex(line => line.startsWith("#EXTINF:"));
    const vod = segment >= 0 && lines.some(l=>l.trim() === "#EXT-X-ENDLIST");
    const excerpt = vod && value.length <= 524288 ? value : lines.slice(0,segment < 0 ? 512 : segment+3).join("\n");
    seen.delete(url); seen.set(url,excerpt);
    let total = [...seen.values()].reduce((n,t)=>n+t.length,0);
    while (seen.size > 24 || total > 4194304) {
      const first = seen.keys().next().value; total -= seen.get(first).length; seen.delete(first);
    }
  }
  Object.defineProperty(window,"__akisPlayerLists",{configurable:true,value:()=>Array.from(seen,([url,text])=>({url,text}))});
  for (const key of ["text","arrayBuffer"]) {
    const original = Response.prototype[key];
    Response.prototype[key] = function(...args) {
      const result = original.apply(this,args);
      result.then(value => observe(this.url,value)).catch(()=>{});
      return result;
    };
  }
  const send = XMLHttpRequest.prototype.send;
  XMLHttpRequest.prototype.send = function(...args) {
    this.addEventListener("load",() => {
      if (this.status >= 200 && this.status < 300 && ["","text","arraybuffer"].includes(this.responseType))
        observe(this.responseURL,this.response);
    },{once:true});
    return send.apply(this,args);
  };
})();
