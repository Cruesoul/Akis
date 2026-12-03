importScripts("hls-lists.js");
const host = "com.akis.downloads";
const send = message => chrome.runtime.sendNativeMessage(host, message);
chrome.runtime.onConnect.addListener(port => {
  if(port.name==="session-file"){
    const sender=port.sender;
    if(sender?.id!==chrome.runtime.id || !sender.tab || sender.tab.incognito || !sender.url?.startsWith("https://"))return port.disconnect();
    const origin=new URL(sender.url).origin;
    const key="session."+origin;
    let native,started=false,closed=false;
    port.onDisconnect.addListener(()=>{closed=true;native?.disconnect();});
    port.onMessage.addListener(async message=>{
      try{
        if(!started){
          started=true;
          if(message.action!=="sessionFile" || new URL(message.url).origin!==origin ||
              new URL(sender.tab.url).origin!==origin || !(await chrome.storage.local.get(key))[key] || closed)throw Error();
          native=chrome.runtime.connectNative(host);
          native.onMessage.addListener(reply=>{if(!closed)port.postMessage(reply);});
          native.onDisconnect.addListener(()=>{void chrome.runtime.lastError;if(!closed)port.disconnect();});
        }else if(!native || !["chunk","finish"].includes(message.action))throw Error();
        native.postMessage(message);
      }catch{port.disconnect();}
    });
    return;
  }
  if (port.name !== "save-recording" || port.sender?.id !== chrome.runtime.id || !port.sender.tab) return;
  const native = chrome.runtime.connectNative(host);
  let first = true;
  port.onMessage.addListener(message => {
    const action = first ? "recording" : "chunk";
    if (message.action !== action) { native.disconnect(); port.disconnect(); return; }
    first = false;
    native.postMessage(message);
  });
  native.onMessage.addListener(reply => port.postMessage(reply));
  native.onDisconnect.addListener(() => { void chrome.runtime.lastError; port.disconnect(); });
  port.onDisconnect.addListener(() => native.disconnect());
});
const http = value => typeof value === "string" && /^https?:\/\//i.test(value);
const mediaKey = tabId => "media." + tabId;
const handoffKey = id => "download." + id;
const pending = new Set();
let writes = Promise.resolve();

function serialize(action) {
  const next = writes.then(action);
  writes = next.catch(error => console.warn(error.message));
  return next;
}

function xTrack(url) {
  const u = new URL(url);
  if (u.hostname !== "video.twimg.com") return null;
  const m = u.pathname.match(/^\/(amplify_video|ext_tw_video|tweet_video)\/(\d+)\/(.*)$/);
  if (!m) return null;
  const path = m[3], size = path.match(/\/(\d+)x(\d+)\//);
  const hls = /\.m3u8$/i.test(path);
  let role = "file";
  if (hls) role = /\/mp4a\//.test(path) ? "audio" : /\/(?:avc1|hvc1|av01|vp09)\//.test(path) ? "video" : "master";
  else if (/^aud\/|\/(?:avc1|hvc1|av01|vp09)\/\d+\/\d+\//.test(path) || /\.(m4s|ts)$/i.test(path)) role = "part";
  return {id:m[2],role,height:Number(size?.[2]) || 0,quality:size ? Number(size[1])*Number(size[2]) : Number(path.match(/\/mp4a\/(\d+)\//)?.[1]) || 0};
}
function fbTrack(url, mime = "") {
  const u = new URL(url);
  if (!/(^|\.)fbcdn\.net$/i.test(u.hostname) || !/\.mp4$/i.test(u.pathname)) return null;
  // Preserve the signed query exactly, including the escaping of unrelated fields.
  const query = u.search.slice(1).split("&").filter(s => !/^(bytestart|byteend)=/i.test(s));
  const full = u.origin + u.pathname + (query.length ? "?" + query.join("&") : "");
  let meta = {}, id;
  try {
    const json = atob((u.searchParams.get("efg") || "").replace(/-/g,"+").replace(/_/g,"/"));
    meta = JSON.parse(json);
    id = json.match(/"video_id"\s*:\s*"?(\d+)/)?.[1];
  } catch {}
  const tag = String(meta.vencode_tag || "");
  const role = /audio|aac|opus/i.test(tag) || /^audio\//i.test(mime) ? "audio" : /dash/i.test(tag) ? "video" : "file";
  return {url:full,id,role,rate:Number(meta.bitrate) || 0,duration:Number(meta.duration_s) || null};
}
function youtubeTrack(url, type = "") {
  const u = new URL(url), q = u.searchParams;
  if (!u.hostname.endsWith(".googlevideo.com") || u.pathname !== "/videoplayback") return undefined;
  const mime = (q.get("mime") || type).split(";")[0].toLowerCase();
  if (!/^(audio|video)\/(mp4|webm)$/.test(mime) || !q.has("id") || q.has("sq") ||
      q.get("ump") === "1" || q.get("sabr") === "1" || /yt-ump/i.test(type) ||
      q.has("range") && [q.get("sparams"),q.get("lsparams")].join(",").split(",").includes("range")) return null;
  const query = u.search.slice(1).split("&").filter(v => !v.startsWith("range=")).join("&");
  return {url:u.origin + u.pathname + "?" + query,id:q.get("id"),muxed:["18","22","37","38","59","78"].includes(q.get("itag")),
    audio:mime.startsWith("audio/"),format:mime.split("/")[1].toUpperCase(),
    bytes:Number(q.get("clen")) || null,duration:Number(q.get("dur")) || null,ad:q.get("source") === "yt_ads"};
}
function groupVideos(items) {
  const groups = new Map(), other = [];
  const facebook = new Map();
  const youtube = new Map();
  for (const v of items) {
    const yt = youtubeTrack(v.url,v.mime);
    if (yt !== undefined) {
      if (!yt) continue;
      const key = (yt.ad ? "ad/" : "") + yt.id, role = yt.audio ? "audio" : yt.muxed ? "muxed" : "video";
      if (!youtube.has(key)) youtube.set(key,{});
      const g = youtube.get(key), bytes = yt.bytes || v.bytes;
      if (!g[role] || bytes > g[role].bytes) g[role] = {...v,...yt,bytes};
      continue;
    }
    const fb = fbTrack(v.url,v.mime);
    if (fb) {
      const key = fb.id || fb.url;
      if (!facebook.has(key)) facebook.set(key,{});
      const g = facebook.get(key);
      if (!g[fb.role] || fb.rate > g[fb.role].rate) g[fb.role] = {...v,...fb,
        bytes:v.url === fb.url ? v.bytes : null,duration:v.duration || fb.duration};
      continue;
    }
    const x = xTrack(v.url);
    if (!x) { other.push(v); continue; }
    if (x.role === "part") continue;
    if (!groups.has(x.id)) groups.set(x.id,{});
    const group = groups.get(x.id);
    if (!group[x.role] || x.quality > group[x.role].pixels)
      group[x.role] = {...v,pixels:x.quality,height:x.height || v.height};
  }
  for (const g of youtube.values()) {
    const best = g.video && g.audio ? g.video : g.muxed || g.video;
    if (!best) continue;
    const a = best === g.video ? g.audio : null;
    other.push({...best,kind:"ytmedia",audioUrl:a?.url,videoOnly:best === g.video && !a,
      bytes:best.bytes && (!a || a.bytes) ? best.bytes + (a?.bytes || 0) : null,
      title:best.ad ? "YouTube reklamı" : "YouTube videosu",name:"YouTube-" + best.id + ".mkv"});
  }
  for (const [id,g] of facebook) {
    const best = g.file || g.video;
    if (!best) continue;
    const audio = best === g.video ? g.audio : null;
    const bytes = best.bytes && (!audio || audio.bytes) ? best.bytes + (audio?.bytes || 0) : null;
    const estimate = best.rate && best.duration && (!audio || audio.rate) ? (best.rate + (audio?.rate || 0))*best.duration/8 : null;
    other.push({...best,kind:"fbmp4",format:"MP4",audioUrl:audio?.url,
      bytes:bytes || estimate,estimated:!bytes && !!estimate,videoOnly:best.role === "video" && !audio,
      name:best.id ? "Facebook-" + id + ".mp4" : best.name});
  }
  for (const [id,g] of groups) {
    const best = g.file || (g.video && g.audio ? g.video : g.master || g.video);
    if (best) other.push({...best,xId:id,name:"X-" + id + (best.kind === "hls" ? ".mkv" : ".mp4"),
      audioUrl:best === g.video ? g.audio?.url : undefined});
  }
  return other;
}
function candidate(url, mime = "", fromVideo = false) {
  if (!http(url) || url.length > 32768) return null;
  const path = new URL(url).pathname;
  const yt = youtubeTrack(url,mime);
  if (yt !== undefined) return yt ? {url:yt.url,mime:yt.audio ? "audio/"+yt.format.toLowerCase() : "video/"+yt.format.toLowerCase(),bytes:yt.bytes} : null;
  if (xTrack(url)?.role === "part") return null;
  if (playlistPath(url) && (fromVideo || /mpegurl/i.test(mime) || /(?:master|playlist|sublist|index|manifest|\d{3,4}p)/i.test(path.split("/").pop()))) {
    return {url,name:path.split("/").pop(),kind:"hls",format:"HLS",pendingList:true};
  }
  if (/\.(ts|m4s|cmfv|cmfa|mpd|m4a|aac)$/i.test(path) || /video\/mp2t|dash\+xml/i.test(mime)) return null;
  const hls = /\.m3u8$/i.test(path) || /mpegurl/i.test(mime);
  const match = path.match(/\.(mp4|webm|m4v|mov|ogv|mkv)$/i);
  if (!hls && !match && !/^video\//i.test(mime) && !fromVideo) return null;
  const subtype = mime.split(/[;/]/)[1]?.toLowerCase();
  const container = ({mp4:"mp4",webm:"webm",quicktime:"mov",ogg:"ogv","x-matroska":"mkv"})[subtype] || match?.[1];
  const format = hls ? "HLS" : container?.toUpperCase() || "Bilinmiyor";
  let name = path.split("/").pop() || "video";
  try { name = decodeURIComponent(name); } catch {}
  if (!hls && !match && container) name += "." + container.toLowerCase();
  const fb = fbTrack(url,mime);
  return {url:fb?.url || url, name, format, mime, kind: hls ? "hls" : "file"};
}

async function remember(tabId, media) {
  const key = mediaKey(tabId);
  const data = await chrome.storage.session.get(key);
  const list = data[key] || [];
  const existing = list.find(item => item.url === media.url);
  if (existing) {
    if (!media.bytes || existing.bytes === media.bytes) return;
    existing.bytes = media.bytes;
    await chrome.storage.session.set({[key]:list});
    return;
  }
  // Bound session storage even for sites issuing many signed URLs.
  list.unshift(media);
  while (list.length > 36 || JSON.stringify(list).length > 90000) list.pop();
  await chrome.storage.session.set({[key]: list});
  const count = groupVideos(list).filter(v=>!v.pendingList || !audioListName(v.url)).length;
  await chrome.action.setBadgeText({tabId, text: count ? String(count) : ""});
}
function resourceBytes(status, header) {
  const range = header("content-range")?.match(/^bytes\s+\d+-\d+\/(\d+)$/i);
  const value = Number(range ? range[1] : status === 200 ? header("content-length") : null);
  return Number.isSafeInteger(value) && value > 0 ? value : null;
}
chrome.webRequest.onHeadersReceived.addListener(details => {
  if (details.tabId < 0 || details.incognito || details.statusCode < 200 || details.statusCode >= 300) return;
  const header = name => details.responseHeaders?.find(h => h.name.toLowerCase() === name)?.value;
  const mime = header("content-type") || "";
  if (details.method !== "GET" && new URL(details.url).hostname.endsWith(".googlevideo.com")) return;
  const media = candidate(details.url, mime);
  if (media) {
    if (media.kind !== "hls")
      media.bytes = media.bytes || resourceBytes(media.url === details.url ? details.statusCode : 206, header);
    serialize(() => remember(details.tabId, media));
  }
}, {urls:["http://*/*","https://*/*"]}, ["responseHeaders"]);
chrome.webNavigation.onCommitted.addListener(({tabId, frameId}) => {
  if (frameId === 0) serialize(async () => {
    await chrome.storage.session.remove(mediaKey(tabId));
    await chrome.action.setBadgeText({tabId, text:""});
  });
});
chrome.tabs.onRemoved.addListener(tabId => serialize(() => chrome.storage.session.remove(mediaKey(tabId))));

async function pageVideos(tabId, diagnostics = {}) {
  await writes;
  const key = mediaKey(tabId);
  const tab = await chrome.tabs.get(tabId);
  const xPage = /^https:\/\/(?:www\.)?(?:x|twitter)\.com\//i.test(tab.url || "");
  const fbPage=/^https:\/\/(?:[a-z0-9-]+\.)?facebook\.com\//i.test(tab.url || "");
  const players = [];
  const found = new Map(((await chrome.storage.session.get(key))[key] || []).map(v => [v.url,v]));
  try {
    const frames = await chrome.scripting.executeScript({target:{tabId, allFrames:true}, func: () => {
      const result = [];
      const resources = performance.getEntriesByType("resource");
      const hasList = resources.some(r=>/\/(?:sublist|playlist|master|index)[^/?#]*\.txt(?:[?#]|$)/i.test(r.name));
      if (hasList) {
        const urls = new Set();
        for (const r of resources) {
          if (!/^https?:\/\//i.test(r.name) || !/\.(?:txt|m3u8)(?:[?#]|$)/i.test(r.name) || urls.has(r.name)) continue;
          urls.add(r.name); result.push({url:r.name,listProbe:true});
          if (urls.size >= 48) break;
        }
      }
      const onFacebook = /(^|\.)facebook\.com$/.test(location.hostname);
      const onX = /(^|\.)(?:x|twitter)\.com$/i.test(location.hostname);
      if (onX) {
        const urls = new Set();
        for (const r of [...resources].reverse()) {
          if (!/^https:\/\/video\.twimg\.com\//i.test(r.name) || !/\.(?:mp4|m3u8)(?:[?#]|$)/i.test(r.name)) continue;
          if (!urls.has(r.name)) result.push({url:r.name});
          urls.add(r.name);
          if (urls.size >= 64) break;
        }
      }
      if (onFacebook) {
        const seen = new Set();
        for (const resource of performance.getEntriesByType("resource").reverse()) {
          const u = new URL(resource.name,location.href);
          if (!u.hostname.endsWith(".fbcdn.net") || !/\.mp4$/i.test(u.pathname) || seen.has(u.pathname)) continue;
          seen.add(u.pathname); result.push({url:resource.name});
          if (seen.size >= 48) break;
        }
      }
      for (const element of document.querySelectorAll("video,video source,a[href]")) {
        const link = element.tagName === "A";
        if(result.length>=100 && !onX)break;
        if(link && result.length>=100)continue;
        const url = link ? element.href : element.currentSrc || element.src;
        if (!url || (link && !/\.(mp4|webm|m4v|mov|ogv|mkv|m3u8)([?#]|$)/i.test(url))) continue;
        const player = link ? null : element.closest("video");
        const current = !!player && player.currentSrc === url;
        const posterId = player?.poster?.match(/\/(?:amplify_video|ext_tw_video)_thumb\/(\d+)\//)?.[1];
        let fbId;
        if (onFacebook && current) {
          // Only links local to this video count. Suggested reels elsewhere in the article can belong to another player.
          for(let box=player;box && box!==document.body;box=box.parentElement){
            if(box.querySelectorAll("video").length>1)break;
            const ids=new Set();
            for(const link of box.querySelectorAll('a[href*="/reel/"],a[href*="/videos/"],a[href*="/watch"]')){
              const u=new URL(link.href);
              if(!/(^|\.)facebook\.com$/i.test(u.hostname))continue;
              const id=u.pathname.match(/\/(?:reel|videos)\/(\d+)(?:\/|$)/)?.[1] || (u.pathname==="/watch/" && u.searchParams.get("v"));
              if(id && /^\d{1,20}$/.test(id))ids.add(id);
            }
            if(ids.size===1){fbId=[...ids][0];break;}
            if(ids.size>1 || box.matches('article,[role="article"],[role="dialog"],main'))break;
          }
        }
        let area=0, post, foreground=false;
        if ((onX || onFacebook) && current) {
          const rect=player.getBoundingClientRect();
          area=Math.max(0,Math.min(rect.right,innerWidth)-Math.max(rect.left,0)) *
            Math.max(0,Math.min(rect.bottom,innerHeight)-Math.max(rect.top,0));
          if(area>0){
            const x=(Math.max(0,rect.left)+Math.min(innerWidth,rect.right))/2;
            const y=(Math.max(0,rect.top)+Math.min(innerHeight,rect.bottom))/2;
            foreground=document.elementsFromPoint(x,y).includes(player);
          }
          const article=player.closest('article,[data-testid="tweet"]');
          post=player.closest('a[href*="/video/"]')?.href;
          if (!post && article?.querySelectorAll("video").length===1)
            post=article.querySelector('time')?.closest('a[href*="/status/"]')?.href;
        }
        result.push({url, area, foreground, post, posterId, fbId, mime:element.type || "", fromVideo:!link, current, playing:current && !player.paused && !player.ended,
          title:current ? player.title || player.getAttribute("aria-label") : null,
          duration:current && Number.isFinite(player.duration) ? player.duration : null,
          live:current && player.duration === Infinity,
          height:current ? player.videoHeight : 0});

      }
      return result;
    }});
    for (const frame of frames) for (const raw of frame.result || []) {
      if (raw.current) diagnostics.playerSeen = true;
      if ((xPage || fbPage) && raw.playing && raw.area>0) players.push(raw);
      const item = candidate(raw.url, raw.mime, raw.fromVideo || raw.listProbe);
      if (raw.current && raw.posterId) {
        for (const v of found.values()) if (xTrack(v.url)?.id === raw.posterId)
          Object.assign(v,{current:true,player:true,playing:raw.playing,duration:raw.duration,title:raw.title});
      }
      if (!item) continue;
      const entry = found.get(item.url) || item;
      if (raw.current || !entry.current) {
        if (raw.current || raw.fromVideo) entry.player = true;
        if (raw.current) Object.assign(entry, {current:true,playing:raw.playing,duration:raw.duration,live:raw.live,height:raw.height,title:raw.title});
      }
      found.set(item.url, entry);
    }
  } catch { /* Restricted browser pages cannot be inspected. */ }
  try {
    const frames = await chrome.scripting.executeScript({target:{tabId,allFrames:true},world:"MAIN",
      func:()=>typeof window.__akisPlayerLists === "function" ? window.__akisPlayerLists() : []});
    for (const {result} of frames) for (const row of (Array.isArray(result) ? result.slice(-24) : [])) {
      if (!http(row?.url) || typeof row.text !== "string" || row.text.length > 524288) continue;
      const list = parseList(row.text,row.url);
      if (list) found.set(row.url,{...found.get(row.url),url:row.url,name:new URL(row.url).pathname.split("/").pop() || "video",
        kind:"hls",format:"HLS",observedList:list});
    }
  } catch { /* Restricted frames may not expose their player. */ }
  await resolveTextLists(found);
  const videos = groupVideos(found.values()).sort((a,b) => Number(!!a.audioOnly)-Number(!!b.audioOnly) || Number(!!b.playing)-Number(!!a.playing) || Number(!!b.master)-Number(!!a.master) || Number(!!b.current)-Number(!!a.current) || Number(!!b.player)-Number(!!a.player));
  if (!xPage && !fbPage) return videos;
  const player=players.sort((a,b)=>Number(b.foreground)-Number(a.foreground) || b.area-a.area)[0];
  if(fbPage)return selectFacebookVideo(videos,tab.url,player,diagnostics);
  return selectXVideo(videos,tab.url,player,diagnostics);
}

function xPost(url) {
  if(!url)return null;
  const match=url.match(/^https:\/\/(?:www\.)?(?:x|twitter)\.com\/([a-z0-9_]{1,15}\/status\/\d{1,20}(?:\/video\/[1-4])?)\/?(?:[?#].*)?$/i);
  return match ? "https://x.com/"+match[1] : null;
}
async function selectXVideo(videos,page,player,diagnostics) {
  const pagePost=xPost(page);
  const explicit=pagePost && /\/video\/[1-4]$/.test(pagePost);
  const post=explicit ? pagePost : xPost(player?.post) || pagePost;
  const playerId=player?.posterId || (http(player?.url) ? xTrack(player.url)?.id : null);
  let primary=videos.find(v=>playerId && v.xId===playerId);
  if(explicit && xPost(player?.post)!==pagePost)primary=null;
  if(post && (explicit || !primary)) {
    const media=await send({action:"xvideo",url:post}).catch(()=>null);
    if(media?.ok) {
      const candidateRow=candidate(media.url);
      if(candidateRow){
        const id=xTrack(media.url)?.id || media.id;
        videos=videos.filter(v=>v.url!==media.url && (!id || v.xId!==id));
        primary={...candidateRow,xId:id,title:"Gönderinin videosu",name:"X-"+id+".mp4",
          duration:media.duration,height:media.height,playing:!!playerId && playerId===id};
      }
    }
  }
  if(post || player){
    diagnostics.focusedVideo=true;
    if(primary)return [{...primary,primaryVideo:true},...videos.filter(v=>v!==primary)];
    diagnostics.unmatchedVideo=true;
  }
  return videos;
}

function facebookPostId(page){
  const u=new URL(page);
  const id=u.pathname.match(/\/(?:reel|videos)\/(\d{1,20})(?:\/|$)/)?.[1] ||
    (/^\/watch\/?$/.test(u.pathname) && u.searchParams.get("v"));
  return id && /^\d{1,20}$/.test(id) ? id : null;
}
async function selectFacebookVideo(videos,page,player,diagnostics){
  const pageId=facebookPostId(page);
  const direct=http(player?.url) ? fbTrack(player.url) : null;
  const scoped=videos.find(v=>player?.fbId && v.id===player.fbId && v.duration>0 &&
    player.duration>0 && Math.abs(v.duration-player.duration)<0.12);
  const id=direct?.id || scoped?.id || pageId || player?.fbId;
  let primary=id ? videos.find(v=>v.id===id && v.kind==="fbmp4") : null;
  if(!primary && direct && (!id || direct.id===id))primary=videos.find(v=>v.url===direct.url);
  if(!primary && id){
    const post="https://www.facebook.com/"+(page.includes("/reel/")?"reel/"+id:"watch/?v="+id);
    const media=await send({action:"fbvideo",url:post}).catch(()=>null);
    if(media?.ok && media.id===id)primary={url:media.url,kind:"fbmp4",format:"MP4",id,
      title:"Gönderinin videosu",name:"Facebook-"+id+".mp4",height:media.height,duration:media.duration};
  }
  if(!primary && !id && player?.duration>0){
    // CDN metadata is independent of DOM playback flags and can distinguish a unique visible reel.
    const matches=videos.filter(v=>v.kind==="fbmp4" && v.duration>0 && Math.abs(v.duration-player.duration)<0.12);
    if(matches.length===1)primary=matches[0];
  }
  if(id || player){
    diagnostics.focusedVideo=true;
    if(primary)return [{...primary,primaryVideo:true,playing:!!player && (!pageId || direct?.id===id || player.fbId===id)},
      ...videos.filter(v=>v!==primary && v.url!==primary.url).map(v=>({...v,playing:false}))];
    diagnostics.unmatchedVideo=true;
  }
  return videos;
}

async function release(id, action) {
  const [item] = await chrome.downloads.search({id});
  if (item?.state === "in_progress" && (action === "cancel" || item.paused))
    await chrome.downloads[action](id);
  await chrome.storage.local.remove(handoffKey(id));
}

async function siteExcluded(url) {
  if (!http(url)) return false;
  const key="exclude."+new URL(url).hostname;
  return !!(await chrome.storage.local.get(key))[key];
}
async function intercept(item) {
  const url = http(item.url) ? item.url : item.finalUrl;
  if (!http(url) || item.incognito || item.byExtensionId || item.state !== "in_progress" || item.paused ||
      (item.danger && item.danger !== "safe" && item.danger !== "allowlistedByPolicy")) return;
  if ((await chrome.storage.local.get("capture")).capture === false || await siteExcluded(http(item.referrer) ? item.referrer : url)) return;
  const sessionKey="session."+new URL(http(item.referrer)?item.referrer:url).origin;
  if((await chrome.storage.local.get(sessionKey))[sessionKey])return;
  const id = item.id, key = handoffKey(id);
  const job = crypto.randomUUID().replaceAll("-", "");
  pending.add(id);
  let paused = false;
  try {
    await chrome.storage.local.set({[key]:{job, accepted:false}});
    await chrome.downloads.pause(id);
    paused = true;
    const reply = await send({action:"add", id:job, url, name:(item.filename || "").split(/[\\/]/).pop(), source:"opera",expectedBytes:Math.max(0,item.totalBytes || 0)});
    if (!reply?.ok) throw new Error(reply?.error || "Akış'a ulaşılamadı.");
    await chrome.storage.local.set({[key]:{job:reply.id || job, accepted:true}});
  } catch (error) {
    if (paused) await release(id, "resume");
    else await chrome.storage.local.remove(key);
    console.warn(error.message);
  } finally { pending.delete(id); }
}
chrome.downloads.onCreated.addListener(item => intercept(item).catch(e => console.warn(e.message)));

// Keep Opera's original request paused until the desktop copy succeeds.
// A login-protected or expired GET can fall back to Opera's original download.
let checking = false;
async function synchronize() {
  if (checking) return;
  checking = true;
  try {
    const state = await chrome.storage.local.get(null);
    const entries = Object.entries(state).filter(([key]) => key.startsWith("download.") && !pending.has(Number(key.slice(9))));
    for (let offset = 0; offset < entries.length; offset += 160) {
      const batch = entries.slice(offset, offset + 160);
      const reply = await send({action:"status", ids:batch.map(([,v]) => v.job)}).catch(() => null);
      for (const [key, value] of batch) {
        const id = Number(key.slice(9)), status = reply?.states?.[value.job];
        try {
          if (status === "done" || (status === "missing" && value.accepted)) await release(id, "cancel");
          else if (status === "error" || (!value.accepted && (!status || status === "missing"))) await release(id, "resume");
        } catch (error) {
          // Opera may temporarily refuse to resume one item. Keep its record for the next alarm.
          console.warn(error.message);
        }
      }
    }
  } finally { checking = false; }
}
chrome.alarms.onAlarm.addListener(alarm => { if (alarm.name === "sync") synchronize().catch(e => console.warn(e.message)); });
async function ensureAlarm() {
  if (!await chrome.alarms.get("sync")) await chrome.alarms.create("sync", {periodInMinutes:1});
}
ensureAlarm().catch(e => console.warn(e.message));

async function updateDownloadUi() {
  if (chrome.downloads.setUiOptions) {
    const prefs = await chrome.storage.local.get(null);
    await chrome.downloads.setUiOptions({enabled:prefs.capture === false || Object.keys(prefs).some(k=>k.startsWith("exclude."))});
  }
}
updateDownloadUi().catch(e => console.warn(e.message));
chrome.storage.onChanged.addListener((changes, area) => {
  if (area === "local" && (changes.capture || Object.keys(changes).some(k=>k.startsWith("exclude.")))) updateDownloadUi().catch(e => console.warn(e.message));
});

chrome.runtime.onMessage.addListener((message, sender, respond) => {
  if (message.action === "link" && sender.id === chrome.runtime.id && sender.tab && !sender.tab.incognito && http(sender.url) && http(message.url)) {
    siteExcluded(sender.tab.url || sender.url).then(skip => skip ? {ok:false} : send({action:"add", url:message.url, name:message.name, source:"opera"})).then(respond, () => respond({ok:false}));
    return true;
  }
  if (sender.url !== chrome.runtime.getURL("popup.html")) return;
  async function dispatch() {
    if (message.action === "list") {
      const diagnostics = {};
      return {ok:true, videos:await pageVideos(message.tabId,diagnostics),diagnostics};
    }
    if (message.action === "qualities") return await send({action:"qualities",url:message.url});
    if (message.action === "ping") return await send({action:"ping"});
    if (message.action === "add") return await send({action:"add", url:message.url, audioUrl:message.audioUrl,
      expectedBytes:message.expectedBytes || message.bytes || 0,quality:message.kind === "ytpage" ? message.quality : undefined,duration:message.duration,videoList:message.videoList,audioList:message.audioList,name:message.name, kind:message.kind, source:"video"});
    return {ok:false};
  }
  dispatch().then(respond, () => respond({ok:false, error:"Masaüstü bağlantısı kurulamadı. Akis.exe’yi bir kez açın."}));
  return true;
});
