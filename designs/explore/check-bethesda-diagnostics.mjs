// SPDX-License-Identifier: 0BSD
// node check-bethesda-diagnostics.mjs [native-probe.json]
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import { diagnostics, displayRow, registryRows, snapshotTsv } from "./public/demo/bethesda-diagnostics.js";

const input = JSON.parse(await readFile(new URL("./public/demo/models/bethesda-diagnostics.json", import.meta.url)));
const rows=registryRows(input);
const cpu=rows.filter(row=>row[1]==="CpuCache").reduce((sum,row)=>sum+row[2],0);
assert.equal(cpu,32*1024**2);
assert.deepEqual([...new Set(rows.map(row=>row[1]))],
  ["CpuCache","GpuResident","GpuAttributed","GpuMeta","DiskCache","MappedFile","Queue","SessionScope"]);
const tsv = snapshotTsv(rows);
const lines = tsv.trimEnd().split("\r\n");
assert.equal(lines[0],"Name\tCategory\tBytes\tEntries\tHits\tMisses\tEvictions\tQueueDepth\tInFlight\tProcessed\tFailures");
assert.equal(lines.length,12);
for(const line of lines.slice(1)){
  const items=line.split("\t");
  assert.equal(items.length,11);
  for(const n of items.slice(2))assert.match(n,/^\d+$/);
}
const displayed=rows.map(r=>displayRow(r,true));
assert.deepEqual(displayed[0],["LandscapeTexturePalette","1.5 MB","48","94.0 %","3","—","—","—","282","18"]);
assert.equal(displayed[2][3],"—");
assert.deepEqual(displayed[8],["Model previews","—","—","—","—","3 / 1","128","2","—","—"]);
if(process.argv[2]){
  const native=JSON.parse(await readFile(process.argv[2],"utf8"));
  assert.equal(native.cpu,cpu);
  assert.deepEqual(native.displayed,displayed);
  assert.equal(native.tsv,tsv);
  console.log("Gallery and browser snapshot bytes and all 110 displayed values match.");
}

// Drive the browser's actual handlers without a renderer or clipboard access.
class Element {
  children=[]; props={}; textContent=""; selectedIndex=0;
  constructor(tag){this.tag=tag}
  setAttribute(k,v){this.props[k]=v}
  append(...nodes){for(const n of nodes){this.children.push(n);if(typeof n==="string")this.textContent+=n;else n.parent=this}}
  replaceChildren(...nodes){this.children=[];this.append(...nodes)}
  insertBefore(node,ref){
    node.remove();node.parent=this;
    this.children.splice(ref?this.children.indexOf(ref):this.children.length,0,node);
  }
  remove(){if(this.parent){const list=this.parent.children;list.splice(list.indexOf(this),1)}this.parent=null}
  add(n){if(n.selected)this.selectedIndex=this.children.length;this.append(n)}
  get firstChild(){return this.children[0]}
  get options(){return this.children}
  *all(){yield this;for(const n of this.children)if(n instanceof Element)yield* n.all()}
}
let callback,visibility,copied;
const readings=[{name:"https://review.test/demo/models/data.json",decodedBodySize:2000,transferSize:800,responseStatus:200}];
const doc={
  hidden:false,createElement:t=>new Element(t),
  addEventListener(k,f){if(k==="visibilitychange")visibility=f},
  removeEventListener(k,f){if(k==="visibilitychange"&&visibility===f)visibility=null}
};
Object.assign(globalThis,{
  document:doc, Option:class extends Element{constructor(t,v,d,s){super("option");this.selected=s;this.textContent=t}},
  location:{origin:"https://review.test",hash:"#diagnostics/nv"},
  history:{replaceState(s,t,v){location.hash=v}},
  setInterval(fn,ms){assert.equal(ms,1000);callback=fn;return fn},
  clearInterval(id){if(id===callback)callback=null}
});
Object.defineProperty(globalThis,"performance",{value:{getEntriesByType:()=>readings}});
Object.defineProperty(globalThis,"navigator",{value:{clipboard:{writeText:async text=>{copied=text}}}});
const root=new Element("main");
const find=(tag,title)=>[...root.all()].find(n=>n.tag===tag&&(!title||n.textContent===title));
const leave=diagnostics(root,input);
const table=find("tbody"), live=table.children[1];
const source=find("select"), pause=find("label","Pause refresh").firstChild;
assert.equal(live.children[2].textContent,"1");
readings.push({...readings[0],transferSize:0});
callback();
assert.equal(table.children[1],live);
assert.equal(live.children[3].textContent,"50.0 %");
pause.checked=true;pause.onchange();assert(!callback);
source.selectedIndex=1;source.onchange();
assert(pause.disabled&&!callback);
assert.equal(table.children.length,19);
assert.equal(find("strong","32.0 MB").textContent,"32.0 MB");
const counters=find("label","Show hits and misses").firstChild;
counters.checked=true;counters.onchange();
assert.equal(table.children[1].children.length,10);
await find("button","Copy snapshot").onclick();
assert.equal(copied,tsv);
source.selectedIndex=0;source.onchange();
assert(!callback&&!pause.disabled);
pause.checked=false;pause.onchange();
assert(callback);
doc.hidden=true;visibility();assert(!callback);
doc.hidden=false;visibility();assert(callback);
leave();assert(!visibility&&!callback);
location.hash="#diagnostics/nv/registry";
const restore=diagnostics(root,input);
assert(!callback&&find("select").selectedIndex===1);
restore();
const fallback=diagnostics(root,null);
assert(callback&&find("select").options[1].disabled);
fallback();
console.log("Validated category totals, frozen registry, table identity, pause, visibility, clipboard payload, deep link and live fallback.");
