// SPDX-License-Identifier: 0BSD
// node offline-levels.mjs <private Site public folder> <private output folder>
// Bundle the nine reviewed GBA levels. Never commit the generated private artwork.
import {readFile,writeFile,mkdir} from "node:fs/promises";
import {fileURLToPath} from "node:url";
import {join,resolve} from "node:path";
// The Site already has the verified GBA pack. Keep the default offline page self-contained.
const linked=process.argv.length===5 && process.argv[4]==="--linked";
if(process.argv.length!==4 && !linked)throw Error("Expected the private media and output folders.");
const media=resolve(process.argv[2]),out=resolve(process.argv[3]);
const src=fileURLToPath(new URL("./public/demo/",import.meta.url));
const vendor=join(media,"boards/assets/vendor"),maps=join(media,"demo/models/neversoft-gba");
const names=["panes","stored-zip","neversoft-level-render","neversoft-gba-surface","neversoft-gba-view",
  "neversoft-gba-render","neversoft-gba-export","neversoft-gbc"];
const read=path=>readFile(path,"utf8");
const [js,css,three,controls,license,index,data]=await Promise.all([
  Promise.all(names.map(key=>read(join(src,key+".js")))),
  Promise.all(["workspace","panes","neversoft-levels"].map(key=>read(join(src,key+".css")))),
  read(join(vendor,"three.module.min.js")),read(join(vendor,"controls/OrbitControls.js")),
  read(join(vendor,"LICENSE")),read(join(maps,"index.json")),linked?null:readFile(join(maps,"maps.bin"))
]);
const modules=Object.fromEntries(names.map((key,i)=>[key,js[i]]));
const url=text=>"data:text/javascript;base64,"+Buffer.from(text).toString("base64");
const refs={"three":linked?"./boards/assets/vendor/three.module.min.js":url(three),"gba/OrbitControls.js":url(controls)};
function once(text,before,after){
  if(text.split(before).length!==2)throw Error("Update the offline levels loader for "+before);
  return text.replace(before,()=>after);
}
// A file URL has an opaque origin. Supply one classic worker with no further
// module requests. Only the math, surface and renderer run inside the worker.
const worker='"use strict";\n'+[
  modules["neversoft-gba-surface"].split("export function surfaceGlb")[0],
  modules["neversoft-level-render"].split("export function levelRenderControls")[0],
  modules["neversoft-gba-render"]
].join("\n").replace(/^import .*;$/gm,"").replace(/^export /gm,"");
for(const name of linked?[]:names){
  if(name==="neversoft-gba-render")continue;
  let text=modules[name].replace(/from "\.\/([-\w]+\.js)"/g,'from "gba/$1"');
  if(name==="neversoft-gba-view")text=once(text,"../boards/assets/vendor/controls/OrbitControls.js","gba/OrbitControls.js");
  if(name==="neversoft-gba-export")text=once(text,'new URL("./neversoft-gba-render.js",import.meta.url),{type:"module"}','globalThis.renderWorker');
  if(name==="neversoft-gbc"){
    text=once(text,'import("./neversoft-gba-view.js")','import("gba/neversoft-gba-view.js")');
    text=once(text,'fetch(new URL(base+file,import.meta.url),{signal})','globalThis.readLevel(file,signal)');
  }
  if(text.includes('from "./'))throw Error("Unresolved module in "+name);
  refs["gba/"+name+".js"]=url(text);
}
if(linked)delete refs["gba/OrbitControls.js"];
const json=x=>JSON.stringify(x).replaceAll("<","\\u003c");
const loader=linked?
  ""
  : `function decode(bytes){
  return Uint8Array.fromBase64?Uint8Array.fromBase64(bytes):Uint8Array.from(atob(bytes),c=>c.charCodeAt(0));
}
const assets={"index.json":${json(index)},"maps.bin":decode("${data.toString("base64")}")};
globalThis.readLevel=(name,signal)=>{signal.throwIfAborted();return new Response(assets[name])};`;
const html=`<!doctype html>
<html lang="en"><head>
<meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; img-src blob: data:; style-src 'unsafe-inline'; script-src data: 'unsafe-inline' ${linked?"'self'":""}; worker-src blob:; ${linked?"connect-src 'self'; ":""}base-uri 'none'">
<title>Levels · Neversoft Multitool concept</title>
<style>
${css.join("\n")}
body#offline{height:100dvh;display:flex;flex-direction:column;overflow:hidden}
#offline [hidden]{display:none!important}
#offline #content{flex:1;min-height:0;min-width:0}
#menu{padding:8px 12px;background:#1c1c1c;border-bottom:1px solid var(--edge);display:flex;align-items:center;gap:12px;flex-wrap:wrap}
#menu strong{font-size:15px;margin-right:auto}
#menu small{color:var(--muted);font-size:12px}
#menu a{color:var(--accent);text-decoration:none}
#menu a:hover{text-decoration:underline}
#menu button{font-size:13px}
#help{background:var(--pane);color:inherit;width:min(92vw,460px);padding:20px;border:1px solid var(--edge);border-radius:6px}
#help form{text-align:right}#help pre{white-space:pre-wrap;font-size:12px}
#help::backdrop{background:#0009}
@media(max-width:660px){#menu{gap:6px 10px}#menu small{display:none}}
</style>
<script type="importmap">${json({imports:refs})}</script></head>
<body id="offline" class="nmt-level-page">
<header id="menu"><a href="./index.html?view=nmt-levels" id="back" hidden>‹ Review</a>
<strong>THPS2 · Game Boy Advance</strong><small>Neversoft Multitool · Maps concept</small>
<button id="reloadSource">Reload</button><button id="tips">Help</button></header>
<dialog id="help"><h2>Review the nine levels</h2>
<p>Use <b>2D</b> to compare artwork, the collision heightfield and the overlay. Each checked image keeps its own layer.</p>
<p>In <b>3D</b>, drag to orbit or click a surface to inspect it. In <b>Export</b>, change the projection and compass direction without moving the orbit camera. The static preview also works when WebGL is unavailable.</p>
<p><b>Convert checked levels</b> always uses your checks. Use Review output to compare proposed GLB and Blender filenames without writing files.</p>
<p>Check two or more levels for a ZIP of renders. Other levels use default rails and artwork. The current camera and the original layer images have separate save buttons.</p>
<details><summary>Three.js license</summary><pre>${license.replaceAll("&","&amp;").replaceAll("<","&lt;")}</pre></details>
<form method="dialog"><button>Close</button></form></dialog>
<main id="content">Opening the terrain…</main>
<script type="module">
const el=id=>document.getElementById(id);
el("back").hidden=!new URLSearchParams(location.search).has("review");
el("tips").onclick=()=>el("help").showModal();
el("reloadSource").onclick=()=>location.reload();
${linked?"":`globalThis.renderWorker=URL.createObjectURL(new Blob([${json(worker)}],{type:"text/javascript"}));`}
${loader}
const map=await import("${linked?"./demo":"gba"}/neversoft-gbc.js");
if(!map.cartridgeRoute()||map.cartridgeRoute().platform!=="GBA")
  history.replaceState(null,"","#maps/t2/gba2/0/0/art/3d/rails/render/1/0/1536");
map.showCartridge(el("content"),map.cartridgeRoute());
window.onhashchange=()=>location.reload();
</script></body></html>`;
await mkdir(out,{recursive:true});
await writeFile(join(out,"levels.html"),html);
console.log(linked?"Linked GBA levels":"Offline GBA levels",JSON.parse(index).games[0].levels.length,Buffer.byteLength(html),"bytes");
