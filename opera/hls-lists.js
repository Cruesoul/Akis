// Only inspect playlist candidates already requested by the player's tab.
function playlistPath(url) {
  if (!http(url)) return false;
  const path = new URL(url).pathname;
  return /\.txt$/i.test(path) || /\/(?:master|playlist|index|sublist)(?:[-_][\w-]+)?$/i.test(path);
}
function audioListName(url) {
  return /(?:^|[_/.-])(?:aud(?:io)?|ses)\d*(?:[_.-]|$)/i.test(new URL(url).pathname.split("/").pop());
}
function vodSnapshot(lines,base) {
  if (!lines.includes("#EXT-X-ENDLIST")) return null;
  const out = [];
  const absolute = ref => {
    const u = new URL(ref,base);
    if (!http(u.href) || u.username || u.password) throw Error("Geçersiz parça adresi");
    return u.href;
  };
  try {
    for (const line of lines) {
      if (!line.startsWith("#")) out.push(absolute(line));
      else if (line === "#EXTM3U" || /^#EXT(?:INF:|-X-(?:VERSION:|TARGETDURATION:|MEDIA-SEQUENCE:|DISCONTINUITY$|DISCONTINUITY-SEQUENCE:|BYTERANGE:|ENDLIST$|PLAYLIST-TYPE:|INDEPENDENT-SEGMENTS$))/.test(line)) out.push(line);
      else if (line.startsWith("#EXT-X-MAP:")) {
        const uri = line.match(/(?:[:,])URI="([^"]+)"/)?.[1];
        if (!uri) return null;
        const range = line.match(/,BYTERANGE="([\d@]+)"/)?.[1] || line.match(/:BYTERANGE="([\d@]+)"/)?.[1];
        out.push('#EXT-X-MAP:URI="'+absolute(uri)+'"'+(range ? ',BYTERANGE="'+range+'"' : ""));
      }
      else if (line.startsWith("#EXT-X-KEY:") && !/^#EXT-X-KEY:METHOD=NONE$/.test(line) ||
               /^#EXT-X-(?:DEFINE|GAP|SKIP|PART|I-FRAMES-ONLY)/.test(line)) return null;
    }
    const body = out.join("\n")+"\n";
    return body.length <= 524288 ? body : null;
  } catch { return null; }
}
function parseList(text, base) {
  const lines = text.replace(/^\uFEFF/,"").trim().split(/\r?\n/).map(s=>s.trim()).filter(Boolean);
  if (lines[0] !== "#EXTM3U") return null;
  const children = new Set();
  const resolve = uri => {
    try { const url = new URL(uri,base); return http(url.href) ? url.href : null; } catch { return null; }
  };
  let video = false, variant = false, segments = false;
  const variants = [];
  const audioGroups = new Map();
  const attr = (line,key) => line.match(new RegExp("(?:[:,])"+key+'="([^"]+)"'))?.[1];
  for (const line of lines.slice(1)) {
    if (line.startsWith("#EXT-X-STREAM-INF:")) { variant = line; continue; }
    if (variant && !line.startsWith("#")) {
      const uri = resolve(line);
      if (uri) {
        children.add(uri);
        const codecs = variant.match(/\bCODECS="([^"]+)"/i)?.[1];
        if (/\bRESOLUTION=/i.test(variant) || !codecs || /avc|hev|hvc|vp0?[89]|av01|dvhe|dvh1|theora/i.test(codecs)) {
          video = true;
          variants.push({uri,audio:attr(variant,"AUDIO")});
        }
      }
      variant = false;
    }
    if (line.startsWith("#EXT-X-MEDIA:")) {
      const uri = line.match(/(?:[:,])URI="([^"]+)"/)?.[1];
      if (uri && resolve(uri)) children.add(resolve(uri));
      const group = attr(line,"GROUP-ID");
      if (group && /[:,]TYPE=AUDIO(?:,|$)/.test(line)) {
        if (!audioGroups.has(group)) audioGroups.set(group,[]);
        const tracks = audioGroups.get(group);
        if (/,DEFAULT=YES(?:,|$)/.test(line)) tracks.unshift(uri ? resolve(uri) : null);
        else tracks.push(uri ? resolve(uri) : null);
      }
    }
    if (line.startsWith("#EXTINF:")) segments = true;
  }
  if (!children.size && !segments) return null;
  return {children:[...children],master:video,audioOnly:!video && (children.size > 0 || audioListName(base)),snapshot:segments && !video ? vodSnapshot(lines,base) : null,
    variants:variants.map(v=>({uri:v.uri,audio:v.audio ? audioGroups.get(v.audio) || [] : [null]}))};
}
function playingVariant(list, available) {
  function observed(url) {
    if (available.has(url)) return url;
    const u = new URL(url);
    // Some players append a session query to the unsigned reference in the master.
    if (u.search) return null;
    const matches = [...available].filter(item=>{
      const other = new URL(item);
      return u.origin === other.origin && u.pathname === other.pathname;
    });
    return matches.length === 1 ? matches[0] : null;
  }
  for (const variant of list.variants) {
    const url = observed(variant.uri);
    if (!url) continue;
    for (const ref of variant.audio) {
      if (ref === null) return {url};
      const audio = observed(ref);
      if (audio && new URL(audio).protocol === "https:" && new URL(audio).hostname === new URL(url).hostname)
        return {url,audio};
    }
  }
  return null;
}
async function inspectList(url) {
  const response = await fetch(url,{credentials:"omit",signal:AbortSignal.timeout(3500)});
  if (!response.ok || !response.body) return null;
  const reader = response.body.getReader(), decoder = new TextDecoder();
  let text = "", length = 0;
  try {
    while (true) {
      const {value,done} = await reader.read();
      if (done) break;
      length += value.length;
      if (length > 1048576) return null;
      text += decoder.decode(value,{stream:true});
      if (text.trimStart().length >= 7 && !text.trimStart().startsWith("#EXTM3U")) return null;
    }
  } finally { await reader.cancel(); }
  return parseList(text + decoder.decode(),response.url);
}
async function resolveTextLists(found) {
  const rows = [...found.values()];
  if (!rows.some(v=>v.observedList || playlistPath(v.url))) return;
  const candidates = rows.filter(v=>v.observedList || playlistPath(v.url) || v.kind === "hls" && !xTrack(v.url));
  // Inspect likely master lists first, even when several frames reported audio.
  candidates.sort((a,b)=>Number(!!b.observedList?.master)-Number(!!a.observedList?.master) || Number(audioListName(a.url))-Number(audioListName(b.url)));
  const children = new Set();
  const played = new Set(rows.filter(v=>v.observedList && !v.observedList.master).map(v=>v.url));
  const available = new Set(played);
  const masters = [];
  const captured = new Map();
  for (let i=0; i<Math.min(candidates.length,16); i+=4) {
    await Promise.all(candidates.slice(i,i+4).map(async v=>{
      const list = v.observedList || await inspectList(v.url).catch(()=>null);
      if (!list) {
        if (audioListName(v.url)) { v.pendingList = false; v.audioOnly = true; }
        else if (v.pendingList) found.delete(v.url);
        return;
      }
      v.kind = "hls"; v.format = "HLS"; v.bytes = null; v.pendingList = false;
      v.audioOnly = list.audioOnly;
      if (list.master) {
        v.title = "Ana yayın listesi"; v.master = true;
        masters.push({v,list});
        for (const uri of list.children) children.add(uri);
      } else {
        available.add(v.url);
        if (list.snapshot) captured.set(v.url,list.snapshot);
      }
    }));
  }
  for (const {v,list} of masters) {
    const selected = playingVariant(list,played) || playingVariant(list,available);
    if (selected) {
      v.downloadUrl = selected.url; v.audioUrl = selected.audio;
      v.videoList = captured.get(selected.url); v.audioList = captured.get(selected.audio);
      children.add(selected.url); if (selected.audio) children.add(selected.audio);
    }
  }
  for (const row of found.values()) {
    if (row.pendingList || children.has(row.url)) found.delete(row.url);
    else if (captured.has(row.url)) row.videoList = captured.get(row.url);
    delete row.observedList;
  }
}
