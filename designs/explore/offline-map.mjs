// SPDX-License-Identifier: 0BSD
// node offline-map.mjs <private Site public directory> <private output directory>
// Assemble only the connected map and its reviewed fixtures. Never commit the generated file.
import { readFile, mkdir, writeFile } from "node:fs/promises";
import { resolve, join } from "node:path";
import { fileURLToPath } from "node:url";

const linked = process.argv.length === 5 && process.argv[4] === "--linked";
if (!linked && process.argv.length !== 4) throw Error("Expected the Site public directory and a private output directory.");
const demo = fileURLToPath(new URL("./public/demo/", import.meta.url));
const source = resolve(process.argv[2]);
const vendor = join(source, "boards/assets/vendor");
const output = resolve(process.argv[3]);
const map = join(source, "demo/models/bethesda-world");
const text = file => readFile(file, "utf8");
const modules = ["bethesda-world", "bethesda-terrain", "bethesda-world-inspector", "bethesda-world-export",
  "bethesda-performance", "bethesda-map-plan", "bethesda-map-camera", "png-chunks", "stored-zip", "panes"];
const imports = {};
const assets = {};
const encode = value => JSON.stringify(value).replaceAll("<", "\\u003c");
function include(key, js) {
  imports[key] = "data:text/javascript;base64," + Buffer.from(js).toString("base64");
}
function adapt(js, previous, updated) {
  if (js.split(previous).length !== 2) throw Error("Check the current map resource loader for " + previous);
  return js.replace(previous, () => updated);
}
function fixture(name, bytes) {
  if (linked) {
    assets["./models/" + name] = "./demo/models/" + name;
    return;
  }
  const type = name.endsWith(".png") ? "image/png" : name.endsWith(".json") ? "application/json" : "application/octet-stream";
  assets["./models/" + name] = "data:" + type + ";base64," + bytes.toString("base64");
}
const catalogBytes = await readFile(join(map, "catalog.json"));
const { worlds } = JSON.parse(catalogBytes);
fixture("bethesda-world/catalog.json", catalogBytes);
const names = ["markers.png"];
for (const world of worlds) {
  if (!world.bounds) continue;
  for (const layer of ["land", "vertex", "regions", "textures", "nav"]) names.push(world.id + "-" + layer + ".png");
  if (world.sampledObjects) names.push(world.id + "-references.bin");
}
const css = await Promise.all(["workspace", "panes", "bethesda-world"].map(key => text(join(demo, key + ".css"))));
const [license, three, controls, media, sources, settings] = await Promise.all([
  text(join(vendor, "LICENSE")), text(join(vendor, "three.module.min.js")), text(join(vendor, "controls/OrbitControls.js")),
  Promise.all(names.map(n => readFile(join(map, n)))),
  Promise.all(modules.map(n => text(join(demo, n + ".js")))),
  Promise.all(["new-vegas-performance.json", "world-category-colors.json", "new-vegas-map-categories.json"]
    .map(async n => [n,await readFile(join(demo, "models", n))])),
]);
names.forEach((name, i) => fixture("bethesda-world/" + name, media[i]));
settings.forEach(([name, bytes]) => fixture(name, bytes));
if (linked) imports.three = "./boards/assets/vendor/three.module.min.js";
else include("three", three);
include("map/OrbitControls.js", controls);
include("map/local.js", 'export const asset = name => document.getElementById("map-assets").resources[name];\n' +
    'export const readAsset = name => globalThis.' + (linked ? 'readMap' : 'fetch') + '(asset(name));');
for (const [i, name] of modules.entries()) {
  // Keep the original module graph, including circular imports. File URLs cannot
  // import adjacent modules in most browsers, so resolve them with an inline map.
  let js = sources[i].replace(/(\bfrom\s*["'])\.\/([-\w]+\.js)(["'])/g, "$1map/$2$3");
  if (name === "bethesda-terrain") {
    js = adapt(js, "../boards/assets/vendor/controls/OrbitControls.js", "map/OrbitControls.js");
    js = adapt(js, 'img.src = root + world.id + "-" + key + ".png";',
                   'img.src = asset(root + world.id + "-" + key + ".png");');
  }
  if (name === "bethesda-world") {
    js = adapt(js, 'atlas.src = dir + "markers.png";', 'atlas.src = asset(dir + "markers.png");');
  }
  if (name === "bethesda-terrain" || name === "bethesda-world") {
    js = 'import {asset,readAsset as fetch} from "map/local.js";\n' + js;
  }
  // The full workspace owns the Records route. The offline package has a visual comparison.
  if (name === "bethesda-world-inspector") {
    js = adapt(js, 'a.href = "#records/nv";',
      'a.textContent="Compare Records"; a.href="./index.html?view=records"; a.hidden=!location.search.includes("review=1");');
  }
  if (/\bfrom\s*["']\.\.?\//.test(js)) throw Error("Unresolved module in " + name);
  include("map/" + name + ".js", js);
}

const html = `<!doctype html>
<html lang="en"><head>
<meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; script-src 'unsafe-inline' data: ${linked ? "'self'" : ""}; style-src 'unsafe-inline'; img-src data: blob: ${linked ? "'self'" : ""}; connect-src ${linked ? "'self'" : "data:"}; base-uri 'none'">
<title>Maps · Bethesda Multitool concept</title><style>
${css.join("\n")}
body#offline {margin:0;height:100dvh;display:flex;flex-direction:column;overflow:hidden}
#offline [hidden]{display:none!important}
#offline #content {flex:1;min-height:0;min-width:0;overflow:auto}
#map-menu{padding:8px 12px;background:#1c1c1c;border-bottom:1px solid var(--edge);display:flex;align-items:center;gap:12px;flex-wrap:wrap}
#map-menu strong{font-size:15px}
#map-menu small{font-size:12px;color:var(--muted);margin-right:auto}
#map-menu a{color:var(--accent);font-size:13px;text-decoration:none}
#map-menu a:hover{text-decoration:underline}
#map-menu select{max-width:100%}
#map-menu label{color:var(--muted);font-size:13px}
#map-help{color:inherit;background:var(--pane);width:min(92vw,440px);margin:auto;padding:20px;border:1px solid var(--edge);border-radius:6px}
#map-help h2{font-size:18px}
#map-help p{margin-block:12px}
#map-help pre{font:12px/1.4 monospace;white-space:pre-wrap}
#map-help::backdrop{background:#0009}
#map-help form{margin-top:18px;text-align:right}
#offline .loading{padding:24px}
@media(max-width:660px){#map-menu{gap:6px 10px}#map-menu label{display:none}#map-menu select{flex:1}}
</style>
<script type="importmap">${encode({imports})}</script></head>
<body id="offline" class="bethesda-world-page">
<header id="map-menu">
  <a id="back" href="./index.html?view=maps" hidden>‹ Review</a>
  <strong>Maps</strong><small>Bethesda Multitool · ${linked ? "Maps concept" : "Offline concept"}</small>
  <label for="example">Example</label>
  <select id="example" aria-label="Map example">
    <option value="filters">Mojave filters</option>
    <option value="inspect?cell=001206D8&amp;object=00153FC7">Hoover Dam interior</option>
    <option value="inspect?cell=000DACAA">Black Mountain</option>
    <option value="performance?view=2d">Performance</option>
    <option value="export?extent=land&amp;tiled=1">Landscape export</option>
  </select>
  <button id="tips">Help</button>
</header>
<main id="content"><p class="loading" role="status">Opening FalloutNV.esm map samples…</p></main>
<dialog id="map-help" aria-labelledby="help-title">
  <h2 id="help-title">Exploring the map</h2>
  <p>Drag or use W, A, S and D to pan. Scroll to zoom around the pointer. R fits the current map. Escape clears the selected object.</p>
  <p>Choose Hoover Dam to inspect the control box. Open Filters on the right and toggle Activator. Return to Inspection to go back to the world.</p>
  <p>This private concept uses a sample of placed objects and terrain. It does not open game files. Exports contain sample data. The 3D view requires WebGL.</p>
  <details><summary>Three.js license</summary><pre>${license.replaceAll("&", "&amp;").replaceAll("<", "&lt;")}</pre></details>
  <form method="dialog"><button autofocus>Close</button></form>
</dialog>
<script type="application/json" id="map-assets">${encode(assets)}</script>
<script>
${linked ? 'globalThis.readMap = url => fetch(url);' : ''}
const assets = document.getElementById("map-assets");
assets.resources = JSON.parse(assets.textContent);
assets.textContent = "";
const content = document.getElementById("content"), example = document.getElementById("example");
document.getElementById("tips").onclick = () => document.getElementById("map-help").showModal();
document.getElementById("back").hidden = new URLSearchParams(location.search).get("review") !== "1";
function failed(error) {
  content.replaceChildren();
  const p = document.createElement("p");
  p.className = "loading";
  p.textContent = "Could not open the map. " + error.message;
  content.append(p);
}
import("map/bethesda-world.js").then(map => {
  async function show() {
    map.leaveBethesdaWorld();
    const route = location.hash.split("/")[2] || "filters";
    const option = Array.from(example.options).find(o => o.value === route) ||
      Array.from(example.options).find(o => o.value.split("?")[0] === route.split("?")[0]);
    example.value = option?.value || "filters";
    content.scrollTop = 0;
    await map.showBethesdaWorld(content, route);
  }
  example.onchange = () => location.hash = "#maps/nv/" + example.value;
  window.onhashchange = () => location.reload();
  return show();
}).catch(failed);
</script></body></html>
`;
await mkdir(output, {recursive:true});
await writeFile(join(output, "mojave.html"), html);
console.log(linked ? "Linked map" : "Offline map", Object.keys(imports).length, "modules,", Object.keys(assets).length,
  "fixtures,", Buffer.byteLength(html), "bytes");
