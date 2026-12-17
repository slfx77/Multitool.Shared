// SPDX-License-Identifier: 0BSD
// Run from designs/explore with Node 22+ and an empty destination outside both input roots.
import {readFileSync, writeFileSync, mkdirSync, readdirSync, existsSync} from "node:fs";
import {dirname, join, relative, resolve, sep} from "node:path";
import {gzipSync, gunzipSync} from "node:zlib";
import {createHash} from "node:crypto";
import {fileURLToPath} from "node:url";
import assert from "node:assert/strict";
import {prepareMixed} from "./prepare-mixed.mjs";
import {adapt} from "./adapt.mjs";
import {audioPeaks} from "./audio-peaks.mjs";
import {stageAweScripts} from "./awe-scripts.mjs";
import {stageAweActors} from "./awe-actors.mjs";
import {stageAweMaps} from "./awe-maps.mjs";
import {stageScriptRecords} from "./script-records.mjs";
import {stageReports} from "./reports.mjs";
import {stageWorldzone} from "./worldzone.mjs";
import {stageCartridgeMaps} from "./cartridge-maps.mjs";

const here = dirname(fileURLToPath(import.meta.url));
const [privateDir, reviewPage, target, travelRoot] = process.argv.slice(2);
assert(privateDir && reviewPage && target, "stage.mjs <pinned public> <review index.html> <fresh destination> [private map public root]");
const dest=resolve(target), sources=[resolve(privateDir),resolve(here,"../public")];
assert(!existsSync(dest) || readdirSync(dest).length === 0, "Use a fresh directory");
const site=readFileSync(reviewPage,"utf8").replaceAll("\r\n","\n");
const screens=JSON.parse(site.split("const views=")[1].split("];\n")[0]+"]").filter(v=>!v.cli);
assert.equal(screens.length,58);
const links=screens.map(({app,route,shot})=>[app.split(" ")[0].toLowerCase(),route,shot.split("/").pop().slice(0,-4)]);
assert.equal(new Set(links.map(l=>l[2])).size,58);

const examples=screens.flatMap((screen,i)=>(screen.examples||[]).map(([,file])=>{
  const route=screen.exampleRoutes?.[file];
  assert(route?.includes("#"),"Missing example destination for "+file);
  return [file.split("/").pop().slice(0,-4),links[i][2],route.slice(route.indexOf("#"))];
}));
assert.equal(new Set(examples.map(([slug])=>slug)).size,examples.length);

const entries=new Map(), sizes=new Map();
function include(folder, allow) {
  for(const source of sources) {
    const root=join(source,folder);
    if(!existsSync(root))continue;
    for(const entry of readdirSync(root,{recursive:true,withFileTypes:true})){
      if(!entry.isFile())continue;
      const full=join(entry.parentPath,entry.name);
      const path=relative(source,full).split(sep).join("/");
      if(allow(path.slice(folder.length+1))) entries.set(path,full);
    }
  }
}
const read=file=>readFileSync(entries.get(file)||join(sources[0],file));
let count=0;
function emit(path,bytes) {
  assert(!/\.(wav|mid|midi|ogg|flac|mp3|mp4|m4a|webm|sf2|dls|esm)$/i.test(path),path);
  assert(!path.endsWith("/midi.json"));
  const out=join(dest,path);
  assert(out.startsWith(dest+sep));
  mkdirSync(dirname(out),{recursive:true});
  writeFileSync(out,bytes);
  const group=path.split("/").slice(0,path.startsWith("demo/models/")?3:2).join("/");
  sizes.set(group,(sizes.get(group)||0)+Buffer.byteLength(bytes));
  count++;
}

include("demo", p=>/^([^/]+\.(js|css)|index\.html|portraits\/[\w-]+\.png)$/.test(p)&&!/^oregon-(banks|midi)\.js$/.test(p));
include("boards/assets",p=>/^([^/]+\.(js|css|html)|vendor\/.+|media\/[^/]+\.(glb|png|webp|json|bin))$/.test(p));
include("boards/dialogue-views-winui",p=>/^[^/]+\.(js|css|html)$/.test(p));
include("boards/revised/img",p=>/^(?:boone-portrait|cowboy-repeater-icon|mojave-640|location_.+|travel_.+|trail_.+|weather_.+|hunt_bg_terrain0_v0|river_(float|ferry)_wagon|hangar.*|skater.*)\.png$/i.test(p));

stageReports(read,emit);
stageScriptRecords(read,emit);
const reviewPublic=dirname(resolve(reviewPage));
if(site.includes("#maps/t2/thaw/")||existsSync(join(reviewPublic,"demo/models/neversoft-worldzone/day.png"))){
  stageWorldzone(reviewPublic,emit,true);
}
stageCartridgeMaps(read,emit);
stageAweMaps(read,emit);
stageAweActors(read,emit);
stageAweScripts(read,emit);

const common=new Set([
  "awe-archive","awe-cabinet","awe-folder-data","awe-folder-dialogue","awe-media",
  "bethesda-archives","bethesda-ddx","bethesda-repack","bethesda-world","dialogue-views",
  "neversoft-data","neversoft-files","neversoft-levels","neversoft-mesh","neversoft-mesh-art",
  "neversoft-mesh-discovery","neversoft-scripts","oregon-guidebook","oregon-trail","oregon-trail-art",
  "record-links","oblivion-mobile"
]);
include("demo/models", p=>{
  if(!p.includes("/"))return /\.(js|json|json\.gz)$/.test(p)&&p!=="oregon-catalog.json"&&p!=="new-vegas-scripts.json";
  const group=p.split("/")[0];
  if(p==="daggerfall-books/index.json")return true;
  if(common.has(group))return /\.(json|gz|bin|png|glb|zip|js|txt|q)$/.test(p);
  if(group==="awe-worlds")return p.startsWith("awe-worlds/level1/");
  if(group==="awe-scripts")return p.endsWith("/model.json.gz")||p.endsWith(".json");
  if(group==="bethesda-files")return p.endsWith(".json")||/NewVegas-(Hair|Review)\.dmp$/.test(p);
  if(group==="oregon-assets")return /(index\.json\.gz|extra-files\.json\.gz|tracks\.json|palette\.rgb)$/.test(p);
  return false;
});
// The older pinned checkout only has representative Form IDs. Keep the
// verified per-version headers from this review when repacking from it.
const orderPath="demo/models/bethesda-files/load-order.json";
const orders=join(reviewPublic,orderPath);
if(existsSync(orders)){
  const model=JSON.parse(readFileSync(orders,"utf8"));
  const base=JSON.parse(read(orderPath));
  assert.deepEqual(model.plugins,base.plugins,"Load-order source hashes changed");
  assert.equal(model.overlaps.length,base.overlaps.length);
  let total=0;
  for(const [i,{records,...group}] of model.overlaps.entries()){
    const {records: original,...expected}=base.overlaps[i];
    assert.deepEqual(group,expected);
    assert.equal(records?.length,group.count,"Generate the load-order headers first");
    assert(records.every(r=>r.versions.length===group.files.length));
    total+=records.length;
  }
  assert.equal(total,780);
  entries.set(orderPath,orders);
}
for(const [path,full] of entries) {
  const bytes=readFileSync(full);
  if(path==="demo/models/bethesda-files/catalog.json"){
    const catalog=JSON.parse(bytes);
    const mixed="demo/models/bethesda-files/NewVegas-Mixed.dmp";
    emit(mixed,prepareMixed(catalog,read(mixed)));
    emit(path,JSON.stringify(catalog)+"\n");
  }else if(/\.(css|js|html)$/.test(path))emit(path,adapt(path,bytes.toString("utf8")));
  else emit(path,bytes);
}
for(const file of ["oregon-midi.js","review-links.js"]){
  const text=readFileSync(join(here,file),"utf8");
  emit("demo/"+file,text.replace("/*SCREEN_ROUTES*/[]", JSON.stringify(links))
    .replace("/*SCREEN_EXAMPLES*/[]", JSON.stringify(examples)));
}
emit("favicon.svg",read("favicon.svg"));
for(const file of ["foundation.js","foundation.css"])emit(file,readFileSync(join(here,file)));

// The old media checkout predates the two Travels sources. Read only the catalog
// and its referenced PNGs from the current review or a fresh private collection.
const tourPath="demo/models/travels-maps/";
const tourRoot=join(travelRoot||dirname(resolve(reviewPage)),tourPath);
const catalogFile=join(tourRoot,"catalog.json");
if(travelRoot||site.includes("#maps/nv/travels/")||existsSync(catalogFile)){
  const source=readFileSync(catalogFile);
  const games=JSON.parse(source);
  assert.deepEqual(games.map(g=>g.id),["stormhold","dawnstar"]);
  const files=new Set();
  for(const game of games){
    assert.equal(game.maps.length,37);
    for(const frame of game.frames){
      for(const image of [frame.art,frame.scene,frame.alt].filter(Boolean)){
        assert(/^[a-z0-9-]+\.png$/.test(image));
        files.add(image);
      }
    }
  }
  assert.equal(files.size,106);
  emit(tourPath+"catalog.json",source);
  for(const image of files)emit(tourPath+image,readFileSync(join(tourRoot,image)));
}

// The pack and model exports stay local. Only file metadata, projected map data and recorded scenes ship.
const zonesFile=join(tourRoot,"zones.json");
if(site.includes("#maps/nv/zones/")||existsSync(zonesFile)){
  const source=readFileSync(zonesFile);
  const catalogs=JSON.parse(source);
  assert.deepEqual(catalogs.map(g=>[g.id,g.zones.length]),[["shadowkey",21],["psp",72]]);
  assert.deepEqual(catalogs.map(g=>[g.files.length,g.files.filter(f=>f.zone).length]),[[275,253],[138,72]]);
  for(const game of catalogs){
    const ids=new Set(game.zones.map(z=>z.id));
    assert.deepEqual(new Set(game.files.map(f=>f.zone).filter(Boolean)),ids);
    for(const f of game.files)assert(Object.keys(f).every(k=>["name","length","zone"].includes(k)));
    for(const z of game.zones){
      assert(z.points.length>=z.count&&z.points.length);
      assert(z.points.every(p=>p.x>=0&&p.y>=0&&p.x<512&&p.y<512&&game.layers[p.layer]));
      if(!z.scene&&z.relief)assert.equal(Buffer.from(z.relief,"base64").length,256*256);
    }
  }
  const scenes=catalogs.flatMap(g=>g.zones.filter(z=>z.scene));
  assert.deepEqual(scenes.map(z=>z.scene),["zone-azra.png","zone-rhalta-1.png","zone-rhalta-2.png"]);
  for(const zone of scenes){
    assert.equal(Buffer.from(zone.relief,"base64").length,512*512);
    assert(zone.points.every(p=>p.x>=0&&p.y>=0&&p.x<512&&p.y<512));
    emit(tourPath+zone.scene,readFileSync(join(tourRoot,zone.scene)));
  }
  emit(tourPath+"zones.json",source);
}

// Keep the original offsets for image and text inspectors. Sound ranges stay empty.
// The interface refuses byte views and export for these rows before slicing any data.
function pack(group,file,rows,allowed) {
  const src=gunzipSync(read(group+file)), dst=Buffer.alloc(src.length);
  function copy(start,n) {
    assert(Number.isInteger(start)&&Number.isInteger(n)&&start>=0&&n>=0&&start+n<=src.length);
    src.copy(dst,start,start,start+n);
  }
  for(const row of rows.filter(allowed)){
    copy(row.start,row.length??row.size);
    if(row.image)copy(row.image.pixels,row.image.length);
  }
  for(const row of rows.filter(r=>!allowed(r))){
    assert(!dst.subarray(row.start,row.start+(row.length??row.size)).some(Boolean));
  }
  emit(group+file,gzipSync(dst,{level:9}));
  return createHash("sha256").update(dst).digest("hex");
}
const recovery="demo/models/awe-recovery/";
emit("demo/awe-peaks.js",audioPeaks(read));
const index=JSON.parse(read(recovery+"index.json"));
index.sha256=pack(recovery,"assets.gz",index.sources.flatMap(s=>s.rows),r=>r.kind==="Canvas"||r.kind==="Shape");
emit(recovery+"index.json",JSON.stringify(index));
const ot="demo/models/oregon-assets/";
for(const prefix of ["","exe-"]) {
  const rows=JSON.parse(gunzipSync(read(ot+prefix+"index.json.gz")));
  pack(ot,prefix+"resources.gz",rows,r=>["RawBitmap","BitmapDescriptor","StandardBitmap","StringTable","RcDataText","Cursor","Resource","Icon"].includes(r.kind));
}
const catalogPath="demo/models/oregon-catalog.json";
const catalog=JSON.parse(read(catalogPath));
for(const r of catalog.rows)if(["LooseMid","LooseWav","EmbeddedWav"].includes(r.kind)){
  delete r.bytes;
  r.previewOnly=true;
}
emit(catalogPath,JSON.stringify(catalog));
const metadata=JSON.parse(read(ot+"midi.json")).map(({name,tracks,resolution,frames,sha256,directory,notes,original})=>
  ({name,tracks,resolution,frames,sha256,directory,noteCount:notes.length,size:Buffer.byteLength(original,"base64")}));
emit(ot+"track-info.json",JSON.stringify(metadata));
console.log(count,"files for",links.length,"views.",Math.round([...sizes.values()].reduce((a,b)=>a+b)/1048576),"MiB");
for(const [path,size] of sizes)if(size>1800000)console.log(path,Math.round(size/1024),"KiB");
