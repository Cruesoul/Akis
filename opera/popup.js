const byId = id => document.getElementById(id);
const request = message => chrome.runtime.sendMessage(message);
function mediaFacts(v) {
  let duration = "Bilinmiyor";
  if (v.live) duration = "Canlı";
  else if (Number.isFinite(v.duration)) {
    const seconds = Math.floor(v.duration);
    duration = (seconds >= 3600 ? Math.floor(seconds / 3600) + ":" : "") +
      String(Math.floor(seconds / 60) % 60).padStart(2,"0") + ":" + String(seconds % 60).padStart(2,"0");
  }
  let size = "Bilinmiyor";
  if (v.bytes > 0) {
    const units = ["B","KB","MB","GB","TB"];
    const i = Math.min(4, Math.floor(Math.log(v.bytes) / Math.log(1024)));
    size = (v.estimated ? "≈ " : "") + (v.bytes / 1024 ** i).toLocaleString("tr-TR",{maximumFractionDigits:1}) + " " + units[i];
  }
  return "Format: " + v.format + (v.height ? " · " + v.height + "p" : "") + "\nSüre: " + duration + "   ·   Boyut: " + size;
}
async function byteLength(url, options) {
  const head = await fetch(url,{...options,method:"HEAD"}).catch(() => null);
  const size = Number(head?.headers.get("content-length"));
  if (head?.status === 200 && size > 0 && !/text\/html/i.test(head.headers.get("content-type") || "")) return size;
  const response = await fetch(url,{...options,headers:{Range:"bytes=0-0"}});
  try {
    if (response.status === 206) return Number(response.headers.get("content-range")?.match(/\/(\d+)$/)?.[1]) || null;
    if (response.status === 200 && !/text\/html/i.test(response.headers.get("content-type") || "")) return Number(response.headers.get("content-length")) || null;
    return null;
  } finally { await response.body?.cancel(); }
}
async function playlistInfo(url, options, depth = 0, snapshot = null) {
  const response = snapshot ? new Response(snapshot) : await fetch(url,options);
  if (!response.ok || !response.body) return {};
  const reader = response.body.getReader(), decoder = new TextDecoder();
  let text = "", length = 0;
  try {
    while (true) {
      const {done,value} = await reader.read();
      if (done) break;
      length += value.length;
      if (length > 1048576) return {};
      text += decoder.decode(value,{stream:true});
    }
  } finally { await reader.cancel(); }
  if (!text.trimStart().startsWith("#EXTM3U")) return {};
  const lines = text.split(/\r?\n/).map(line => line.trim()).filter(Boolean);
  const resolve = path => {
    const base = response.url || url;
    const next = new URL(path,base);
    if (!/^https?:$/.test(next.protocol) || (!snapshot && next.origin !== new URL(base).origin)) throw Error("Farklı medya sunucusu");
    return next.href;
  };
  const variant = lines.findIndex(l => l.startsWith("#EXT-X-STREAM-INF:"));
  if (variant >= 0 && !depth && lines[variant+1] && !lines[variant+1].startsWith("#")) {
    const child = await playlistInfo(resolve(lines[variant+1]),options,1);
    const bandwidth = Number(lines[variant].match(/AVERAGE-BANDWIDTH=(\d+)/)?.[1] || lines[variant].match(/\bBANDWIDTH=(\d+)/)?.[1]);
    if (bandwidth && child.duration) return {duration:child.duration,bytes:child.duration*bandwidth/8,estimated:true};
    return {duration:child.duration};
  }
  if (!lines.includes("#EXT-X-ENDLIST")) return {live:true};
  let duration = 0, seconds = 0, range = 0;
  const segments = [];
  for (const line of lines) {
    if (line.startsWith("#EXTINF:")) seconds = parseFloat(line.slice(8));
    else if (line.startsWith("#EXT-X-BYTERANGE:")) range = parseInt(line.slice(17),10);
    else if (!line.startsWith("#") && seconds > 0) {
      segments.push({url:resolve(line),seconds,range}); duration += seconds; seconds = 0; range = 0;
    }
  }
  if (!segments.length) return {};
  const samples = segments.length <= 3 ? segments : [segments[0],segments[Math.floor(segments.length/2)],segments.at(-1)];
  const sizes = await Promise.all(samples.map(s => s.range || byteLength(s.url,options).catch(() => null)));
  if (sizes.some(n => !n)) return {duration};
  const sampledTime = samples.reduce((sum,s) => sum+s.seconds,0);
  return {duration,bytes:Math.round(sizes.reduce((a,b)=>a+b,0)*duration/sampledTime),estimated:true};
}
async function inspectMedia(v) {
  const options = {credentials:"omit", signal:AbortSignal.timeout(9000)};
  if (v.kind === "hls") {
    const [video,audio] = await Promise.all([playlistInfo(v.downloadUrl || v.url,options,0,v.videoList),v.audioUrl ? playlistInfo(v.audioUrl,options,0,v.audioList) : null]);
    if (video.duration) v.duration = video.duration;
    if (video.live) v.live = true;
    if (video.bytes && (!v.audioUrl || audio?.bytes)) {
      v.bytes = video.bytes + (audio?.bytes || 0); v.estimated = true;
    }
    return;
  }
  const head = async () => {
    if (v.bytes && !v.estimated) return;
    const [video,audio] = await Promise.all([byteLength(v.url,options),v.audioUrl ? byteLength(v.audioUrl,options) : 0]);
    if (video && (!v.audioUrl || audio)) { v.bytes = video + audio; v.estimated = false; }
  };
  const duration = async () => {
    if (Number.isFinite(v.duration) || v.live) return;
    const video = document.createElement("video");
    try {
      await new Promise(resolve => {
        const timer = setTimeout(resolve,5500);
        video.onloadedmetadata = video.onerror = () => { clearTimeout(timer); resolve(); };
        video.preload = "metadata"; video.src = v.url;
      });
      if (Number.isFinite(video.duration)) v.duration = video.duration;
      if (video.videoHeight) v.height = video.videoHeight;
    } finally { video.onloadedmetadata = video.onerror = null; video.removeAttribute("src"); video.load(); }
  };
  await Promise.allSettled([head(), duration()]);
}
const capture = byId("capture");
capture.disabled = true;
chrome.storage.local.get("capture").then(value => { capture.checked = value.capture !== false; capture.disabled = false; });
capture.addEventListener("change", () => chrome.storage.local.set({capture:capture.checked}));
request({action:"ping"}).then(reply => {
  byId("connection").textContent = reply?.ok ? "●  Masaüstü bağlı" : "Akis.exe’yi açın";
  byId("connection").classList.toggle("online", !!reply?.ok);
});
async function refresh() {
  byId("refresh").disabled = true;
  try {
    const [tab] = await chrome.tabs.query({active:true, currentWindow:true});
    const page = new URL(tab.url || "about:blank");
    const site = byId("site-exclude"), siteKey="exclude."+page.hostname;
    byId("site-row").hidden = !/^https?:$/.test(page.protocol);
    site.checked = !!(await chrome.storage.local.get(siteKey))[siteKey];
    site.onchange = () => site.checked ? chrome.storage.local.set({[siteKey]:true}) : chrome.storage.local.remove(siteKey);
    const sessionKey="session."+page.origin;
    byId("session-row").hidden=page.protocol!=="https:" || tab.incognito;
    const session=byId("session-file");
    session.checked=!!(await chrome.storage.local.get(sessionKey))[sessionKey];
    const form=byId("session-form");
    form.hidden=!session.checked || byId("session-row").hidden;
    session.onchange=async()=>{
      if(session.checked)await chrome.storage.local.set({[sessionKey]:true});else await chrome.storage.local.remove(sessionKey);
      form.hidden=!session.checked;
    };
    form.onsubmit=async event=>{
      event.preventDefault();
      const status=byId("session-status"),button=form.querySelector("button");
      try{
        const url=new URL(byId("session-url").value);
        if(url.origin!==page.origin || url.username || url.password)throw Error("Dosya adresi bu HTTPS sitesine ait olmalı.");
        button.disabled=true;status.textContent="Dosya aktarılıyor. Sekmeyi açık tutun.";
        const reply=await chrome.tabs.sendMessage(tab.id,{action:"session-download",url:url.href},{frameId:0});
        if(!reply?.ok)throw Error(reply?.error || "Oturumlu dosya aktarılamadı.");
        status.textContent="Akış’a kaydedildi.";
      }catch(error){status.textContent=error.message;}
      finally{button.disabled=false;}
    };
    const id = page.pathname === "/watch" ? page.searchParams.get("v") : page.pathname.match(/^\/shorts\/([^/]+)$/)?.[1];
    const fullVideo = ["www.youtube.com","youtube.com","m.youtube.com"].includes(page.hostname) && /^[A-Za-z0-9_-]{11}$/.test(id || "");
    const full = byId("full-video");
    full.hidden = !fullVideo; full.disabled = false; full.textContent = "Videonun tamamını indir";
    const quality = byId("quality"), status = byId("quality-status");
    byId("quality-field").hidden = !fullVideo;
    quality.replaceChildren(new Option("En yüksek", ""));
    quality.add(new Option("Yalnızca ses", "audio"));
    status.textContent = "";
    const watchUrl = "https://www.youtube.com/watch?v=" + id;
    const option = quality.options[0];
    if (fullVideo) {
      status.textContent = "Çözünürlükler alınıyor…";
      request({action:"qualities",url:watchUrl}).then(reply => {
        if (quality.options[0] !== option) return;
        if (!reply?.formats?.length) throw Error();
        for (const f of reply.formats) {
          const size = f.bytes > 0 ? " · ≈ " + (f.bytes / 1048576).toLocaleString("tr-TR",{maximumFractionDigits:1}) + " MB" : "";
          const label = f.resolution + "p" + size;
          if (quality.options.length === 2) { quality.options[0].text = "En yüksek (" + label + ")"; quality.options[0].dataset.bytes=f.bytes; }
          const opt=new Option(label,f.quality); opt.dataset.bytes=f.bytes; quality.add(opt);
        }
        status.textContent = "";
      }).catch(() => { if (quality.options[0] === option) status.textContent = "Kalite listesi alınamadı. En yüksek kaliteyle devam edebilirsiniz."; });
    }
    quality.onchange = () => { full.disabled = false; full.textContent = "Videonun tamamını indir"; };
    full.onclick = async () => {
      full.disabled = true;
      try {
        const result = await request({action:"add",kind:"ytpage",quality:quality.value || undefined,expectedBytes:Number(quality.selectedOptions[0]?.dataset.bytes)||0,url:watchUrl,
          name:(tab.title || "YouTube").replace(/ - YouTube$/, "") + ".mkv"});
        if (!result?.ok) throw Error(result?.error || "Akış’a ulaşılamadı.");
        full.textContent = result.duplicate ? "Zaten listede" : result.paused ? "Eklendi · Kuyruk duraklatıldı" : "Kuyruğa eklendi";
      } catch (e) { full.textContent = e.message; full.disabled = false; }
    };
    const control = (action,ad) => chrome.tabs.sendMessage(tab.id,{channel:"yt-player",action,ad},{frameId:0});
    const player = await control("status").catch(()=>null);
    byId("player").hidden = !player?.available;
    if (player?.available) {
      const render = p => {
        byId("player-status").textContent = p.saveError || (p.saving ? "Akış klasörüne kaydediliyor. Sekmeyi açık tutun." : p.recording ? "Kayıt sürüyor. Sekmeyi açık tutun." :
          "Kısmi kayıt, düğmeye bastığınız andan itibaren oynatılan bölümü WebM olarak kaydeder.");
        byId("record").disabled = !!p.saving;
        if (p.saving) setTimeout(() => control("status").then(render).catch(()=>{}),500);
        byId("record").textContent = p.saveError ? "Kaydetmeyi tekrar dene" : p.recording ? "Durdur ve kaydet" : p.ad ? "Oynayan reklamı kaydet" : "Oynayan kısmı kaydet";
        byId("record").onclick = async () => {
          const result = await control(p.saveError ? "retry" : p.recording ? "stop" : "start",p.ad).catch(()=>null);
          if (result?.ok) render(result);
          else byId("player-status").textContent = result?.error || "Oynatıcıya ulaşılamadı.";
        };
      };
      render(player);
    }
    const reply = await request({action:"list", tabId:tab.id});
    if (!reply?.ok) throw new Error("Sayfa taranamadı.");
    if (player?.ad) reply.videos = reply.videos.filter(v=>v.ad);
    byId("list").replaceChildren();
    byId("empty").textContent = reply.diagnostics?.unmatchedVideo ? "Oynatıcıyla eşleşen video bulunamadı. Videoyu oynatıp Yenile’ye basın." : reply.videos.length || fullVideo ? "" : player?.available || reply.diagnostics?.playerSeen ?
      "Oynatıcı algılandı. İndirilebilir görüntü kaynağı henüz bulunamadı." : page.hostname.endsWith(".youtube.com") && page.pathname === "/results" ? "İndirmek istediğiniz videonun başlığına tıklayıp kendi sayfasında açın." : "Video bulunamadı. Videoyu oynatıp Yenile’ye basın.";
    let extras;
    const hiddenProbes = [];
    let probes = Promise.resolve();
    const visible = reply.diagnostics?.focusedVideo ? reply.videos.filter(v=>v.primaryVideo).length : reply.videos.some(v => v.player) ? Math.max(1,reply.videos.filter(v => v.player).length) : 3;
    for (const [index,v] of reply.videos.entries()) {
      const li = document.createElement("li"), info = document.createElement("div"), name = document.createElement("div");
      const meta = document.createElement("div"), button = document.createElement("button");
      info.className = "media"; name.className = "name"; meta.className = "meta";
      name.textContent = v.title || v.name; name.title = v.name;
      meta.textContent = mediaFacts(v);
      const source = document.createElement("div"); source.className = "meta";
      source.textContent = (v.playing ? "Oynatılıyor · " : "") + new URL(v.url).hostname;
      button.textContent = v.videoOnly ? "Sessiz indir" : "Kuyruğa ekle";
      if (v.audioOnly) {
        source.textContent = "Ses listesi algılandı. Görüntü listesini aramak için videoyu oynatıp Yenile’ye basın.";
        button.textContent = "Yalnızca ses"; button.disabled = true;
      }
      if (v.videoOnly) source.textContent += " · Eşleşen ses henüz algılanmadı";
      button.onclick = async () => {
        button.disabled = true;
        try {
          const result = await request({action:"add", ...v, url:v.downloadUrl || v.url});
          if (!result?.ok) throw new Error(result?.error || "Kuyruğa eklenemedi.");
          button.textContent = result.duplicate ? "Zaten listede" : result.paused ? "Kuyruk duraklatıldı" : "Eklendi ✓";
          if (result.paused) meta.textContent += "\nBaşlatmak için Akış’ta Kuyruğu başlat düğmesine basın.";
        } catch (error) { meta.textContent = error.message; meta.classList.add("feedback"); button.disabled = false; }
      };
      info.append(name, source, meta);
      if ((!Number.isFinite(v.duration) || !v.bytes || v.kind === "fbmp4" && v.estimated) && !v.live) {
        const inspect = document.createElement("button"); inspect.className = "inspect"; inspect.textContent = "Bilgileri getir";
        const inspectNow = async () => {
          if (inspect.disabled || !li.isConnected) return;
          inspect.disabled = true; inspect.textContent = "Okunuyor…";
          try { await inspectMedia(v); } catch {}
          if (!button.disabled) meta.textContent = mediaFacts(v);
          inspect.disabled = false;
          if (v.bytes && Number.isFinite(v.duration)) inspect.remove();
          else inspect.textContent = "Yeniden sorgula";
        };
        inspect.onclick = inspectNow;
        if (index < visible) probes = probes.then(inspectNow);
        else hiddenProbes.push(inspectNow);
        info.append(inspect);
      }
      li.append(info, button);
      if (index < visible) byId("list").append(li);
      else {
        if (!extras) {
          const details = document.createElement("details"), summary = document.createElement("summary");
          summary.textContent = "Diğer kaynaklar (" + (reply.videos.length - visible) + ")";
          extras = document.createElement("ul"); details.append(summary, extras);
          details.ontoggle = () => {
            if (details.open) for (const probe of hiddenProbes.splice(0)) probes = probes.then(probe);
          };
          const wrapper = document.createElement("li"); wrapper.append(details); byId("list").append(wrapper);
        }
        extras.append(li);
      }
    }
  } catch (error) { byId("empty").textContent = error.message; }
  finally { byId("refresh").disabled = false; }
}
byId("refresh").onclick = refresh;
refresh();
