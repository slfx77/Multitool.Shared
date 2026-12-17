// SPDX-License-Identifier: 0BSD
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import { rigFolder, rigState, jointPoints, populateRig } from "./public/demo/neversoft-rigs.js";

const data=JSON.parse(await readFile(new URL("./public/demo/models/neversoft-rigs.json",import.meta.url)));
assert.equal(rigFolder.id,"thug2-rigs");
assert.equal(data.joints.length,50);
assert.equal(data.sources.length,10);
assert.deepEqual(data.banks.map(b=>b.clips.length),[49,172,14]);
const human=data.sources.find(s=>s.file==="thps7_human.ske.ngc");
const car=data.sources.find(s=>s.file==="car.ske.ngc");
assert.ok(car.error);
assert.deepEqual(human.mapping.flatMap((n,i)=>n<0?[i]:[]),[15,16,27,28]);
for (let angle=-180;angle<=180;angle++) {
  for (const [x,y] of jointPoints(data.joints,angle))
    assert.ok(x>=9 && x<=591 && y>=9 && y<=551,[angle,x,y].join(" "));
}
const state=rigState(data);
function counts(matching,incompatible,checked) {
  const view=state.snapshot();
  assert.deepEqual([view.visible.length,view.matching,view.incompatible,view.checked],[matching,matching,incompatible,checked]);
}
counts(49,14,49);
let view=state.snapshot();
view.mark(view.visible[0],false);
counts(49,14,48);
assert.equal(state.choose(human),"");
counts(14,49,14);
assert.deepEqual([state.mapped(),state.tracks(),state.track(15),state.track(16),state.track(26)],[48,52,-1,17,-1]);
view=state.snapshot("",true);
assert.equal(view.visible.length,63);
const disabled=view.visible.find(c=>!view.enabled(c));
assert.equal(view.marked(disabled),false);
view.mark(disabled,true);
view.mark(view.visible.find(view.enabled),false);
assert.equal(state.choose(car),car.error);
counts(14,49,13);
state.choose(null);
counts(49,14,48);
state.banks.add(1);
counts(221,14,220);
assert.ok(state.snapshot("  DOUBLEKICKFLIP ").visible.length);
state.choose(human);
counts(14,221,13);

// Exercise the actual handlers without a browser or graphics device.
class Element {
  children=[]; dataset={}; value=""; className="";
  constructor(tag) { this.tag=tag; }
  setAttribute(key,value) { this[key]=value; }
  append(...items) { this.children.push(...items); }
  add(option) { this.append(option); }
  replaceChildren(...items) { this.children=items; }
  set textContent(value) { this.replaceChildren(value); }
  get textContent() { return this.children.map(item=>item.textContent??item).join(""); }
  get elements() { return [this,...this.children.flatMap(item=>item.elements??[])]; }
  querySelector(key) { return this.elements.find(e=>key===e.tag || (key==='[aria-pressed="true"]' && e["aria-pressed"]==="true")); }
  scrollIntoView() {}
}
globalThis.document={createElement:tag=>new Element(tag),createElementNS:(_,tag)=>new Element(tag)};
globalThis.Option=class { constructor(label){this.textContent=label;} };
globalThis.matchMedia=()=>({matches:false});
const shell=new Element("section");
populateRig(shell,data);
const find=fn=>shell.elements.find(fn);
const button=text=>find(e=>e.tag==="button"&&e.textContent===text);
const input=name=>find(e=>e["aria-label"]===name);
const select=(name,i)=>{ const el=input(name);el.selectedIndex=i;el.onchange();assert.equal(el.selectedIndex,0); };
const lookup=(name,value)=>{const el=input(name);el.value=value;el.oninput();};
const text=value=>assert.ok(shell.textContent.includes(value),value);
const circles=()=>shell.elements.filter(e=>e.tag==="circle");
text("50 of 50 source tracks mapped");
text("49 matching · 14 hidden");
assert.equal(circles().length,50);
button("Next").onclick();
text("25–48 of 49");
select("Choose file…",1);
text("48 of 52 source tracks mapped");
text("14 matching · 49 hidden");
lookup("Find a joint","unmapped");
assert.equal(find(e=>e.className==="nr-bones").children.length,2);
circles().find(e=>e.class==="absent").onclick();
text("No source track");
assert.equal(input("Find a joint").value,"");
button("Side").onclick();
assert.equal(find(e=>e.type==="range").value,90);
lookup("Find a clip","pro_idle01");
button("Select none").onclick();
text("13 checked");
select("Choose from archive…",data.sources.indexOf(car)+1);
text("The previous rig is still active.");
text("13 checked");
select("Choose from archive…",data.sources.indexOf(human)+1);
text("global_s.apk.ngc::thps7_human.ske.ngc");
assert.ok(!shell.textContent.includes("previous rig"));
button("Use character rig").onclick();
text("49 checked");
text("No matching clips.");
lookup("Find a clip","");
text("1–24 of 49");
console.log("Rig checks passed. 50 joints, 10 sources, 235 clips, 361 angles and picker, pose, filter, page and check handlers.");
