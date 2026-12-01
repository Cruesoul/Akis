// Runs only in the YouTube tab. Recording begins with an explicit popup action.
(() => {
  let recording, pending, saving = false, saveError = "";
  async function save() {
    if (!pending || saving) return;
    saving = true; saveError = "";
    let port;
    try {
      port = chrome.runtime.connect({name:"save-recording"});
      let ack, fail, closed = false;
      port.onMessage.addListener(reply => reply.ok ? ack?.() : fail?.(Error(reply.error)));
      port.onDisconnect.addListener(() => {
        closed = true;
        fail?.(Error(chrome.runtime.lastError?.message || "Akış bağlantısı kapandı."));
      });
      function send(msg) {
        return new Promise((resolve,reject) => {
          ack = resolve; fail = reject;
          if (closed) reject(Error("Akış bağlantısı kapandı.")); else port.postMessage(msg);
        });
      }
      const {blob,name} = pending;
      await send({action:"recording",name,size:blob.size});
      for (let offset = 0; offset < blob.size; offset += 65536) {
        const bytes = new Uint8Array(await blob.slice(offset,offset+65536).arrayBuffer());
        let binary = "";
        for (let i = 0; i < bytes.length; i += 8192) binary += String.fromCharCode(...bytes.subarray(i,i+8192));
        await send({action:"chunk",data:btoa(binary)});
      }
      pending = null;
    } catch (error) { saveError = "Kayıt yazılamadı. " + error.message; }
    finally { port?.disconnect(); saving = false; }
  }
  const isAd = video => !!video.closest(".ad-showing,.ad-interrupting");
  function currentPlayer() {
    return [...document.querySelectorAll("video")].filter(v => !v.paused && !v.ended && v.readyState >= 2 &&
      v.videoWidth && v.getBoundingClientRect().width > 0).sort((a,b) => Number(isAd(b))-Number(isAd(a)) ||
      b.clientWidth*b.clientHeight-a.clientWidth*a.clientHeight)[0];
  }
  function start(video, expectedAd) {
    if (!video || isAd(video) !== expectedAd) throw Error("Oynatılan içerik değişti. Listeyi yenileyin.");
    if (video.mediaKeys || !video.captureStream || typeof MediaRecorder === "undefined") throw Error("Tarayıcı bu oynatıcıdan kayıt alamıyor.");
    const stream = video.captureStream();
    if (!stream.getVideoTracks().some(t => t.readyState === "live")) {
      stream.getTracks().forEach(t=>t.stop());
      throw Error("Oynatıcı kaydedilebilir görüntü vermedi.");
    }
    const recorder = new MediaRecorder(stream,{mimeType:"video/webm"});
    const chunks = [], src = video.currentSrc, page = location.href;
    const name = (expectedAd ? "YouTube-reklam-" : "YouTube-kayit-") + Date.now() + ".webm";
    let bytes = 0, previousTime = video.currentTime;
    const stop = () => { if (recorder.state !== "inactive") recorder.stop(); };
    const check = () => {
      if (video.currentSrc !== src || location.href !== page || isAd(video) !== expectedAd ||
          !video.isConnected || expectedAd && video.currentTime + 0.5 < previousTime) stop();
      previousTime = video.currentTime;
    };
    recorder.ondataavailable = e => {
      if (e.data.size) { chunks.push(e.data); bytes += e.data.size; }
      if (bytes >= 128*1024*1024) stop();
    };
    recorder.start(500);
    recording = {stop,ad:expectedAd};
    const timer = setInterval(check,200);
    video.addEventListener("ended",stop);
    video.addEventListener("emptied",stop);
    recorder.onstop = () => {
      clearInterval(timer); video.removeEventListener("ended",stop); video.removeEventListener("emptied",stop);
      stream.getTracks().forEach(t=>t.stop()); recording = null;
      if (!chunks.length) return;
      pending = {blob:new Blob(chunks,{type:"video/webm"}),name};
      save();
    };
  }
  chrome.runtime.onMessage.addListener((msg,sender,respond) => {
    if (sender.url !== chrome.runtime.getURL("popup.html") || msg.channel !== "yt-player") return;
    try {
      const v = currentPlayer();
      if (msg.action === "retry") save();
      if (msg.action === "start" && !recording && !pending) start(v,msg.ad);
      if (msg.action === "stop") recording?.stop();
      respond({ok:true,available:!!pending || !!recording || !!v && !v.mediaKeys && !!v.captureStream,saving:saving || msg.action === "stop",
        saveError,recording:!!recording && msg.action !== "stop",ad:recording?.ad ?? (!!v && isAd(v))});
    } catch (e) { respond({ok:false,error:e.message}); }
  });
})();
