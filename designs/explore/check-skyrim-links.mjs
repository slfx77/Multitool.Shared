// SPDX-License-Identifier: 0BSD
// node check-skyrim-links.mjs [path-to-private-public-directory]
import assert from "node:assert/strict";
import {readFile} from "node:fs/promises";
import {join} from "node:path";
import {showSkyrimRecords,skyrimTrail} from "./public/demo/skyrim-records.js";

const root=process.argv[2]||process.env.MULTITOOL_DESIGN_PUBLIC||"public";
const {records,views,diagrams,outside}=JSON.parse(await readFile(join(root,"demo/models/dialogue-views/catalog.json"),"utf8"));
const ids=Object.keys(records), topics=ids.filter(k=>records[k].responses?.length);
assert.equal(ids.length,12106);
assert.equal(views.length,1136);
assert.equal(diagrams.length,9);
assert.equal(topics.length,302);
const branches=new Set(views.flatMap(id=>records[id].links).filter(k=>records[k]?.type==="DLBR"));
const unlisted=new Set(Object.values(outside).flat());
assert.equal(unlisted.size,388);
for(const key of unlisted)assert(!branches.has(key));
for(const k of [...branches,...unlisted]){
  const r=records[k];
  assert.equal(r.count,(r.topics||[]).reduce((n,id)=>n+records[id].count,0),k);
}
const missing=diagrams.flatMap(d=>d.nodes.flatMap(n=>n.forms.filter(k=>!records[k])));
assert.equal(missing.length,55);
for(const k of topics){
  assert.equal(records[k].type,"DIAL");
  for(const response of records[k].responses)assert.equal(records[response]?.type,"INFO");
}
const empty=views.filter(id=>records[id].links.some(k=>records[k]?.type==="DLBR"&&records[k].count===0));
const cross=views.filter(id=>records[id].links.some(k=>records[k]?.type==="DLBR"&&records[k].quest&&records[k].quest!==records[id].quest));
assert.deepEqual([empty.length,cross.length,Object.keys(outside).length],[7,14,72]);
const arvel=records["0003964E"];
assert.equal(records[arvel.quest].name,"The Golden Claw");
assert.equal(views.filter(id=>records[id].quest===arvel.quest).length,4);
assert.deepEqual(arvel.links.map(id=>records[id].count),[17,0,0,0,0,0]);
assert.deepEqual(outside[arvel.quest].map(id=>records[id].count),[0,1]);
assert.equal(diagrams.filter(d=>views.includes(d.file.replace(/\.xml$/i,""))).length,7);
// Some view links point at the same topic more than once. Keep their authored order.
assert.deepEqual(views.flatMap(id=>records[id].links).filter(id=>records[id].type==="DIAL").sort(),
  ["0003BC90","0003BC90","0004B98F","0004B98F","0004B98F"]);
console.log("Plugin filters", {empty:empty.length,cross:cross.length,outside:Object.keys(outside).length});
assert.equal(diagrams[0].nodes.find(n=>n.id==="6").forms[0],"020026B8");

// Exercise the actual route renderer with a small DOM substitute. No network or UI.
class Element{
  children=[]; attributes={};classList={add(){}};isConnected=true;
  constructor(tag){this.tag=tag}
  get textContent(){return this.children.map(n=>typeof n==="string"?n:n.textContent).join("")}
  set textContent(value){this.children=[value]}
  setAttribute(k,v){this.attributes[k]=v}
  append(...nodes){this.children.push(...nodes)}
  add(node){this.append(node)}
  replaceChildren(...nodes){this.children=nodes}
  *all(){yield this;for(const child of this.children)if(child instanceof Element)yield* child.all()}
  querySelector(selector){
    assert.equal(selector,"[aria-current]");
    return [...this.all()].find(n=>n.attributes["aria-current"]);
  }
}
globalThis.document={createElement:t=>new Element(t)};
globalThis.Option=class extends Element{constructor(value){super("option");this.textContent=value}};
globalThis.innerWidth=1280;
let available=false;
globalThis.fetch=async url=>{
  assert.equal(url,"./models/dialogue-views/catalog.json");
  return {ok:available,json:async()=>({records,views,diagrams,outside})};
};
const history=skyrimTrail();
const historyButtons=()=>history.controls(hash=>history.visit(hash)).children;
history.visit("#views/skyrim");
history.rememberDiagram("02002819.xml");
history.visit("#dialogue/skyrim/topic/020026B8");
history.visit("#records/skyrim/020026E5");
historyButtons()[0].onclick();
assert.equal(history.current(),"#dialogue/skyrim/topic/020026B8");
historyButtons()[1].onclick();
assert.equal(history.current(),"#records/skyrim/020026E5");
historyButtons()[0].onclick();
historyButtons()[0].onclick();
assert.equal(history.current(),"#views/skyrim/xml/02002819.xml");
assert(historyButtons()[0].disabled);
history.rememberDiagram("0003964E");
assert.equal(history.current(),"#views/skyrim/plugin/0003964E");
history.visit("#records/skyrim/0003964E");
assert(historyButtons()[1].disabled);
history.visit("#views/skyrim");
assert.equal(history.current(),"#views/skyrim/plugin/0003964E");
history.rememberDiagram(null);
assert.equal(history.current(),"#views/skyrim");
console.log("Back and Forward, branching and plugin and XML return routes passed.");
const content=new Element("main");
const all=()=>[...content.all()];
const href=(path)=>all().some(n=>n.href===path);
const find=tag=>all().find(n=>n.tag===tag);
const render=async(id,talk=false,valid=true)=>{
  let ready=false;
  await showSkyrimRecords(content,id,talk,()=>{ready=true});
  assert.equal(ready,valid);
  assert(href("#views/skyrim"));
  if(valid)assert(content.querySelector("[aria-current]")?.href.endsWith("/"+id),id);
};
await render("020026B8",true,false);
assert.match(content.textContent,/could not be opened/);
available=true;
await render("020026B8",true);
assert(href("#records/skyrim/020026E5")&&href("#records/skyrim/02002804"));
assert(href("#dialogue/skyrim/topic/020026B6"));
assert.match(content.textContent,/Stone-Tush Quicksilver/);
const input=find("input");
input.value="020026B8";input.oninput();
assert.equal(all().filter(n=>n.className==="review-item").length,1);
await render("020026B6",true);
assert.equal(find("input").value,"");
await render("020026B8",true);
assert.equal(find("input").value,"020026B8");
await render("020026E5");
assert(href("#records/skyrim/020026B8"));
await render("02002804");
assert(href("#records/skyrim/020026E5"));
await render("0200281A");
assert(href("#dialogue/skyrim/topic/020026B8"));
await render("0200281A",true,false);
assert(href("#records/skyrim/0200281A"));
await render(missing[0],false,false);
assert.match(content.textContent,/No matching record/);
await render(views[0]);
assert(href("#views/skyrim/plugin/"+views[0]));
const quest=Object.keys(outside).find(k=>records[k]?.type==="QUST");
await render(quest);
assert(href("#views/skyrim/plugin/"+quest));
assert(href("#records/skyrim/"+outside[quest][0]));
const shared=ids.find(k=>records[k].shared);
await render(shared);
assert(href("#records/skyrim/"+records[shared].shared));
console.log("Verified 12,106 record entries, 9 XML sheets, 1,136 plugin views and 388 branches outside views.");
console.log("Topic, INFO, speaker, shared response, quest, diagram and missing record routes, plus filtered selection and source failure passed.");
