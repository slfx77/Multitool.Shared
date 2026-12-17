// SPDX-License-Identifier: 0BSD
// Read-only audit of the private review against this checkout and a capture receipt.
import assert from "node:assert/strict";
import {createHash} from "node:crypto";
import {readFileSync,readdirSync} from "node:fs";
import {dirname,join,resolve} from "node:path";
import {fileURLToPath} from "node:url";
import {adapt} from "./adapt.mjs";

const [directory,receipt]=process.argv.slice(2);
assert(directory,"check-review.mjs <Site public directory> [source-to-deployment.json]");
const site=resolve(directory);
const here=dirname(fileURLToPath(import.meta.url));
const local=join(here,"../public");
const read=path=>readFileSync(path,"utf8").replaceAll("\r\n","\n");
const index=read(join(site,"index.html"));
const screens=JSON.parse(index.split("const views=")[1].split("];\n")[0]+"]");
const web=screens.filter(s=>!s.cli);
const slug=path=>path.split("/").pop().slice(0,-4);
const routes=web.map(v=>[v.app.split(" ")[0].toLowerCase(),v.route,slug(v.shot)]);
const examples=web.flatMap(s=>(s.examples||[]).map(([,f])=>{
  const r=s.exampleRoutes[f];
  assert(r?.includes("#"),f);
  return [slug(f),slug(s.shot),r.slice(r.indexOf("#"))];
}));
let checked=0;
const stale=[];
function check(path,expected){
  checked++;
  if(read(join(site,path))!==expected)stale.push(path);
}
for(const folder of ["demo","boards/assets","boards/dialogue-views-winui"]){
  for(const name of readdirSync(join(local,folder))){
    if(!/\.(js|css|html)$/.test(name))continue;
    // The private review uses the silent MIDI controls in hosted/oregon-midi.js.
    if(folder==="demo" && /^oregon-(banks|midi)\.js$/.test(name))continue;
    const path=folder+"/"+name;
    check(path,adapt(path,read(join(local,path))));
  }
}
for(const file of ["foundation.css","foundation.js"])check(file,read(join(here,file)));
// Verify the silent review includes a coarse outline per eligible WAV and no
// serialized samples. The local generation step checks the private pack digests.
const media=join(site,"demo/models");
const sounds=JSON.parse(read(join(media,"awe-media/catalog.json"))).filter(r=>r.kind==="sounds");
const recovered=JSON.parse(read(join(media,"awe-recovery/index.json"))).sources.flatMap(s=>
  s.rows.filter(r=>r.kind==="Wave"&&!r.silent&&!r.duplicate).map(r=>s.path+"/"+r.offset));
const peaks=read(join(site,"demo/awe-peaks.js"));
const prefix="export const audioPeaks=";
assert(peaks.startsWith(prefix)&&peaks.endsWith(";\n"));
const outlines=JSON.parse(peaks.slice(prefix.length,-2));
assert.deepEqual(Object.keys(outlines).sort(),[...sounds.map(r=>r.file),...recovered].sort());
assert.equal(readdirSync(join(media,"awe-media")).some(n=>n.toLowerCase().endsWith(".wav")),false);
for(const [key,bins] of Object.entries(outlines)){
  const data=Buffer.from(bins,"base64");
  assert.equal(data.length,192,key);
  assert.equal(!data.some(Boolean),key==="voicegamelogos-0.wav",key);
}
console.log(sounds.length,"indexed and",recovered.length,"recovered waveform outlines checked.");
check("demo/oregon-midi.js",read(join(here,"oregon-midi.js")));
check("demo/review-links.js",read(join(here,"review-links.js"))
  .replace("/*SCREEN_ROUTES*/[]",JSON.stringify(routes))
  .replace("/*SCREEN_EXAMPLES*/[]",JSON.stringify(examples)));
check("cli-concepts.html",read(join(local,"cli-concepts.html"))
  .replace('<span class="push long muted">Command-line tools</span>','<a class="push long" href="/index.html" style="color:var(--accent)">Screen review</a>')
  .replace(/const hosted=location\.origin==="https:\/\/[^"]+";/,'const hosted=location.protocol==="https:" || location.hostname==="127.0.0.1";'));
assert.deepEqual(stale,[],"Review files differ from Shared after hosting adjustments: "+stale.join(", "));
console.log(checked,"source files match,",web.length,"screens,",examples.length,"examples.");
// Both Oregon editions also refer to pictures outside the media directory.
// The default travel scene alone does not exercise river or hunting previews.
const atlas=JSON.parse(read(join(site,"demo/models/oregon-trail-art/index.json")));
const art=new Set();
for(const [edition,catalog] of Object.entries(atlas.editions)){
  for(const row of Object.values(catalog.resources)){
    assert(/^\/(?:boards\/revised\/img|demo\/models\/oregon-trail-art\/media)\/[\w-]+\.png$/.test(row.url),row.url);
    const png=readFileSync(join(site,row.url.slice(1)));
    const key=edition+" "+row.url;
    assert.equal(createHash("sha256").update(png).digest("hex"),row.encodedSha256,key);
    assert.equal(png.readUInt32BE(16),row.width,key);
    assert.equal(png.readUInt32BE(20),row.height,key);
    art.add(row.url);
  }
}
console.log(art.size,"distinct Oregon Trail preview images checked.");
if(receipt){
  const rows=JSON.parse(read(receipt));
  const images=new Set(screens.flatMap(s=>[s.shot,s.native,
    ...[s.examples,s.sampleStates,s.appStates].flatMap(group=>(group||[]).map(([,path])=>path))
  ]).filter(Boolean));
  assert.equal(rows.length,images.size);
  const digest=path=>createHash("sha256").update(readFileSync(path)).digest("hex");
  for(const {png,source,sha256} of rows){
    assert(images.delete(png),png);
    assert.equal(digest(source),sha256,source);
    assert.equal(digest(join(site,png)),sha256,png);
  }
  assert.equal(images.size,0);
  console.log(rows.length,"captures match their source files and review copies.");
}
