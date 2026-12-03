const test = require("node:test");
const assert = require("node:assert/strict");
const vm = require("node:vm");
const fs = require("node:fs");
const path = require("node:path");
const { webcrypto } = require("node:crypto");
const code = fs.readFileSync(path.join(__dirname, "../opera/worker.js"), "utf8");

function setup() {
  const noopEvent = {addListener() {}};
  const state = {}, calls = [], item = {id:5,url:"https://example.test/video.mp4",state:"in_progress",paused:false,danger:"safe"};
  let status = "running", offline = false;
  const storage = {
    async get(key) { return key === null ? {...state} : {[key]:state[key]}; },
    async set(values) { Object.assign(state, values); },
    async remove(key) { delete state[key]; }
  };
  const chrome = {
    runtime:{onConnect:noopEvent,onMessage:noopEvent,async sendNativeMessage(_, m) {
      if (offline) throw Error("Host unavailable");
      calls.push(m.action);
      return m.action === "add" ? {ok:true,id:m.id} : {ok:true,states:Object.fromEntries(m.ids.map(id => [id,status]))};
    }},
    webRequest:{onHeadersReceived:noopEvent},webNavigation:{onCommitted:noopEvent},tabs:{onRemoved:noopEvent},
    downloads:{onCreated:noopEvent,async search(){return [item];},async pause(){calls.push("pause");item.paused=true;},
      async resume(){calls.push("resume");item.paused=false;},async cancel(){calls.push("cancel");item.state="interrupted";}},
    alarms:{onAlarm:noopEvent,async get(){return true;}},storage:{local:storage,session:storage,onChanged:noopEvent}
  };
  const env = vm.createContext({chrome, URL, atob, crypto:webcrypto, console:{warn(){}}, item});
  env.importScripts = name => vm.runInContext(fs.readFileSync(path.join(__dirname,"../opera",name),"utf8"),env);
  vm.runInContext(code,env);
  return {chrome,run:js=>vm.runInContext(js,env), state,calls,item, status:value=>status=value, offline:()=>offline=true};
}
test("original is cancelled only after desktop success", async () => {
  const s=setup(); await s.run("intercept(item)"); await s.run("synchronize()");
  assert.deepEqual(s.calls, ["pause","add","status"]); assert.equal(s.item.paused,true);
  s.status("done"); await s.run("synchronize()");
  assert.equal(s.calls.at(-1),"cancel"); assert.deepEqual(s.state,{});
});
test("desktop error or missing host resumes original Opera request", async () => {
  for (const offline of [false,true]) {
    const s=setup(); if(offline)s.offline();
    await s.run("intercept(item)"); s.status("error"); await s.run("synchronize()");
    assert.equal(s.calls.at(-1),"resume"); assert.deepEqual(s.state,{});
  }
});
test("unacknowledged pause is recovered after worker restart", async () => {
  const s=setup(); s.item.paused=true; s.state["download.5"]={job:"abc",accepted:false};
  s.status("missing"); await s.run("synchronize()"); assert.equal(s.calls.at(-1),"resume");
});
test("disabled interception and private downloads stay in Opera", async () => {
  const s=setup(); s.state.capture=false; await s.run("intercept(item)");
  s.state.capture=true; s.item.incognito=true; await s.run("intercept(item)");
  assert.deepEqual(s.calls,[]);
});
test("detects direct video and HLS, skips segments and blob URLs", () => {
  const s=setup();
  assert.equal(s.run('candidate("https://cdn.test/clip.mp4?t=3").format'),"MP4");
  assert.equal(s.run('candidate("https://cdn.test/stream","application/x-mpegURL").kind'),"hls");
  assert.equal(s.run('candidate("https://cdn.test/seg.m4s","video/mp4")'),null);
  assert.equal(s.run('candidate("blob:https://cdn.test/object","",true)'),null);
});
test("video size uses the full resource, never the partial response length", () => {
  const s = setup();
  assert.equal(s.run('resourceBytes(206,k=>({"content-range":"bytes 0-999/7840000","content-length":"1000"})[k])'),7840000);
  assert.equal(s.run('resourceBytes(206,k=>({"content-length":"1000"})[k])'),null);
  assert.equal(s.run('resourceBytes(200,k=>({"content-length":"9000"})[k])'),9000);
});
test("X audio and video playlists yield one downloadable video per asset", () => {
  const s = setup();
  const tracks = ["vid/avc1/0/0/720x1280/init.mp4","aud/mp4a/0/0/128000/init.mp4",
    "pl/mp4a/128000/audio.m3u8","pl/avc1/360x640/small.m3u8","pl/avc1/720x1280/large.m3u8"];
  const rows = s.run("groupVideos(" + JSON.stringify(tracks) + '.map(p=>candidate("https://video.twimg.com/amplify_video/123/"+p)).filter(Boolean))');
  assert.equal(rows.length,1);
  assert.equal(rows[0].height,1280);
  assert.match(rows[0].audioUrl,/audio\.m3u8$/);
  assert.match(rows[0].url,/large\.m3u8$/);
});

test("Facebook byte ranges collapse into a full video and only same-video audio is paired", () => {
  const s = setup();
  function url(id,tag,start) {
    const meta = Buffer.from(JSON.stringify({video_id:id,vencode_tag:tag,duration_s:123,bitrate:80000})).toString("base64url");
    return "https://video.example.fbcdn.net/" + tag + ".mp4?oh=a%2Fb%20c&efg=" + meta + "&bytestart=" + start + "&byteend=" + (start+999);
  }
  const video = url("123","dash_av1",1158), audio = url("123","dash_audio",100), wrong = url("456","dash_audio",50);
  const rows = urls => s.run("groupVideos(" + JSON.stringify(urls) + ".map(u=>candidate(u)))");
  const silent = rows([video,url("123","dash_av1",2010),wrong]);
  assert.equal(silent.length,1);
  assert.equal(silent[0].videoOnly,true);
  assert.equal(silent[0].audioUrl,undefined);
  const [merged] = rows([video,audio,wrong]);
  assert.equal(merged.kind,"fbmp4");
  assert.equal(merged.url,video.split("&bytestart")[0]);
  assert.equal(merged.audioUrl,audio.split("&bytestart")[0]);
  assert.equal(merged.duration,123);
  assert.equal(merged.estimated,true);
});

test("YouTube advertisement audio pairs only with the same asset and ad source", () => {
  const s=setup(), base="https://r1.example.googlevideo.com/videoplayback?";
  const make=(mime,id,source,size)=>base+"id="+id+"&source="+source+"&mime="+encodeURIComponent(mime)+"&clen="+size+"&dur=12&sig=x%2By&range=1-99";
  const urls=[make("video/webm","one","yt_ads",1000),make("audio/webm","one","yt_ads",100),
    make("audio/webm","two","yt_ads",400),make("audio/webm","one","youtube",300)];
  const [v]=s.run("groupVideos("+JSON.stringify(urls)+".map(u=>candidate(u)))");
  assert.equal(v.bytes,1100); assert.equal(v.duration,12); assert.equal(v.ad,true);
  assert.equal(v.audioUrl,urls[1].split("&range")[0]); assert.equal(v.kind,"ytmedia");
  assert.equal(s.run("candidate("+JSON.stringify(urls[0]+"&ump=1")+")"),null);
  assert.equal(s.run("candidate("+JSON.stringify(urls[0]+"&sparams=id,range")+")"),null);
});

test("player-observed master pairs the variant with its declared default audio", async () => {
  const s = setup();
  const url = "https://cdn.test/player";
  const text = ["#EXTM3U",
    '#EXT-X-MEDIA:TYPE=AUDIO,GROUP-ID="other",URI="wrong.txt"',
    '#EXT-X-MEDIA:TYPE=AUDIO,GROUP-ID="a",URI="other-language.txt"',
    '#EXT-X-MEDIA:TYPE=AUDIO,GROUP-ID="a",DEFAULT=YES,URI="sublist_aud1.txt"',
    '#EXT-X-STREAM-INF:BANDWIDTH=800000,RESOLUTION=640x360,AUDIO="a"',
    "sublist_vid1.txt"].join("\n");
  const list = s.run("parseList(" + JSON.stringify(text) + "," + JSON.stringify(url) + ")");
  const selected=s.run("playingVariant("+JSON.stringify(list)+",new Set(['https://cdn.test/sublist_vid1.txt?session=1','https://cdn.test/sublist_aud1.txt']))");
  assert.equal(selected.url,"https://cdn.test/sublist_vid1.txt?session=1");
  assert.equal(selected.audio,"https://cdn.test/sublist_aud1.txt");
  assert.equal(s.run("playingVariant("+JSON.stringify(list)+",new Set())"),null);

});
test("unreadable named audio list remains visible as audio only", async () => {
  const s = setup();
  const row = await s.run('(async()=>{const v=candidate("https://cdn.test/sublist_aud1.txt");const m=new Map([[v.url,v]]);await resolveTextLists(m);return m.get(v.url)})()');
  assert.equal(row.audioOnly,true);
  assert.equal(row.pendingList,false);
});

test("complete unencrypted playlists retain all segments; partial and encrypted lists use their original URLs", () => {
  const s=setup(), source="https://cdn.test/stream/index.txt";
  const read=text=>s.run("parseList("+JSON.stringify(text)+","+JSON.stringify(source)+")");
  const partial="#EXTM3U\n#EXTINF:1,\none.ts\n#EXTINF:2,\ntwo.ts\n";
  assert.equal(read(partial).snapshot,null);
  const complete=partial+"#EXT-X-ENDLIST";
  assert.match(read(complete).snapshot,/https:\/\/cdn.test\/stream\/two.ts/);
  assert.equal(read(complete.replace("#EXTINF:1,",'#EXT-X-KEY:METHOD=AES-128,URI="k"\n#EXTINF:1,')).snapshot,null);
});

test("excluded referring site leaves CDN downloads in the browser", async () => {
  const s=setup();
  s.item.referrer="https://news.example/article";
  s.state["exclude.news.example"]=true;
  await s.run("intercept(item)");
  assert.deepEqual(s.calls,[]);
});

test("an explicit X video selects the post asset over a playing two-second preview",async()=>{
  const s=setup();
  const post="https://x.com/IGN/status/2127764952614080928/video/1";
  const url="https://video.twimg.com/amplify_video/2127764914118742016/vid/avc1/1920x1080/movie.mp4";
  s.chrome.runtime.sendNativeMessage=async(_,m)=>{
    assert.equal(m.url,post);
    return {ok:true,url,id:"2127764914118742016",duration:123.957,height:1080};
  };
  const rows=await s.run("selectXVideo([{url:'https://video.twimg.com/ext_tw_video/2/vid/clip.mp4',xId:'2',duration:2,playing:true}],"+JSON.stringify(post)+",{posterId:'2'}, {})");
  assert.equal(rows[0].url,url);
  assert.equal(rows[0].primaryVideo,true);
  assert.equal(rows[1].duration,2);
  s.offline();
  s.chrome.runtime.sendNativeMessage=async()=>({ok:false});
  const diag=await s.run("(async()=>{const d={}; await selectXVideo([{xId:'2'}],"+JSON.stringify(post)+",{posterId:'2'},d);return d})()");
  assert.equal(diag.unmatchedVideo,true);
});

test("other X sources enqueue without a YouTube format and explicit YouTube choices survive",async()=>{
  const s=setup();let receiver;
  s.chrome.runtime.onMessage.addListener=f=>{receiver=f};
  s.chrome.runtime.getURL=()=>"popup";
  s.run(code.slice(code.lastIndexOf("chrome.runtime.onMessage.addListener")));
  s.chrome.runtime.sendNativeMessage=async(_,m)=>m;
  const click=message=>new Promise(resolve=>receiver({action:"add",...message},{url:"popup"},resolve));
  const [x]=s.run("groupVideos([candidate('https://video.twimg.com/ext_tw_video/2/vid/640x360/video.mp4')])");
  assert.equal(x.quality,undefined);
  assert.equal((await click({...x,quality:230400})).quality,undefined);
  assert.equal((await click({kind:"ytpage",quality:"137+140"})).quality,"137+140");
});

test("visible Facebook Reel beats previously buffered candidates and retains its own audio",async()=>{
  const s=setup(),page="https://www.facebook.com/reel/2055421468969645";
  const rows=[{id:"123",kind:"fbmp4",url:"https://a.fbcdn.net/other.mp4",duration:2,playing:true},
    {id:"2055421468969645",kind:"fbmp4",url:"https://a.fbcdn.net/movie.mp4",audioUrl:"https://a.fbcdn.net/sound.mp4",duration:26.433}];
  const chosen=await s.run("selectFacebookVideo("+JSON.stringify(rows)+","+JSON.stringify(page)+",{url:'blob:example',duration:26.433}, {})");
  assert.equal(chosen[0].id,"2055421468969645");assert.equal(chosen[0].primaryVideo,true);
  assert.equal(chosen[0].audioUrl,rows[1].audioUrl);assert.equal(chosen[1].playing,false);
});

test("Facebook feed declines ambiguous duration; a Reel permalink can resolve a missing player source",async()=>{
  const s=setup();
  const rows=[{id:"11",kind:"fbmp4",duration:2},{id:"22",kind:"fbmp4",duration:2}];
  const diag=await s.run("(async()=>{const d={};await selectFacebookVideo("+JSON.stringify(rows)+",'https://www.facebook.com/',{url:'blob:example',duration:2},d);return d})()");
  assert.equal(diag.unmatchedVideo,true);
  s.chrome.runtime.sendNativeMessage=async(_,m)=>{
    assert.equal(m.action,"fbvideo");assert.equal(m.url,"https://www.facebook.com/reel/2055421468969645");
    return {ok:true,id:"2055421468969645",url:"https://a.fbcdn.net/real.mp4",duration:26.433};
  };
  const chosen=await s.run("selectFacebookVideo([], 'https://www.facebook.com/reel/2055421468969645',null,{})");
  assert.equal(chosen[0].name,"Facebook-2055421468969645.mp4");assert.equal(chosen[0].duration,26.433);
});

test("a session-enabled site's browser download keeps its original authenticated request",async()=>{
  const s=setup();
  s.state["session.https://example.test"]=true;
  await s.run("intercept(item)");
  assert.deepEqual(s.calls,[]);
  assert.equal(s.item.paused,false);
});

test("session file bridge refuses cross-origin, disabled, and private senders",async()=>{
  for(const mode of ["cross-origin","disabled","private"]){
    const s=setup();let connect,listener,disconnected=false,native=false;
    s.chrome.runtime.onConnect.addListener=fn=>{connect=fn};
    s.chrome.runtime.connectNative=()=>{native=true;throw Error("unexpected native connection")};
    s.run(code.slice(code.indexOf("chrome.runtime.onConnect"),code.indexOf("const http")));
    const url="https://example.test/page";
    const port={name:"session-file",sender:{id:"local",url,tab:{url,incognito:mode==="private"}},
      onDisconnect:{addListener(){}},onMessage:{addListener(fn){listener=fn}},disconnect(){disconnected=true}};
    s.chrome.runtime.id="local";
    s.state["session.https://example.test"]=mode!=="disabled";
    connect(port);
    if(listener)await listener({action:"sessionFile",url:mode==="cross-origin"?"https://outside.test/a.zip":url});
    assert.equal(native,false);assert.equal(disconnected,true);
  }
});
