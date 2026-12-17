// SPDX-License-Identifier: 0BSD
// node check-actor-output.mjs
import assert from "node:assert/strict";
import {readFile} from "node:fs/promises";
import {actorPlan} from "./public/demo/actor-output.js";

const samples=new URL("../../tools/Slfx77.Multitool.ControlGallery/Assets/Samples/actors.json",import.meta.url);
const actors=JSON.parse(await readFile(samples,"utf8"));
const npcs=actors.filter(r=>r.kind==="NPC");
const creatures=actors.filter(r=>r.kind==="Creature");
assert.equal(npcs.length,101);
assert.equal(creatures.length,2);

const current="00092BD2", visible=npcs.filter(r=>r.id===current||r.id===npcs[0].id);
assert.equal(visible.length,2);
const options={scope:0,format:0,preset:0,elevation:-14,size:"512",parts:[true,true,true,true]};
const checked=new Set([npcs[0].id,npcs[1].id,creatures[0].id]);
const plan=overrides=>actorPlan(actors,visible,current,checked,{...options,...overrides});
assert.equal(plan().list,current+"   Boone");
assert.equal(plan().angle,-14);
assert.equal(plan({preset:2}).angle,0);
assert.equal(plan({preset:3}).angle,25.66);
assert.equal(plan({scope:1}).list,npcs[0].id+"   "+npcs[0].name);
assert.match(plan({scope:1}).warning,/2 hidden/);
assert.equal(plan({scope:2}).list.split("\n").length,101);
assert.equal(plan({scope:2,preset:1}).summary,"101 NPCs · 404 PNG files · 512 px");
assert.equal(plan({scope:2,preset:3,format:1}).summary,"101 NPCs · 101 GLB files");
assert.equal(plan({format:2}).summary,"1 NPC · 1 Blender (.blend) file");
assert.equal(plan({scope:1,format:2,preset:2}).list,npcs[0].id+"   "+npcs[0].name);
assert.equal(plan({scope:2,format:2,preset:3}).summary,"101 NPCs · 101 Blender (.blend) files");
assert.match(plan({format:2,size:""}).text,/Assembled model\nCreating \.blend files requires Blender 5\.0/);
assert.doesNotMatch(plan({format:1}).text,/Blender/);
assert.doesNotMatch(plan({format:2}).text,/GLB| px|°/);
for(const size of ["", "65.5", "63", "4097", "NaN"])assert.equal(plan({size}).text,"");
for(const size of ["64","4096"])assert(plan({size}).text.includes(size+" px"));
assert(plan({format:1,size:""}).text.includes("Assembled model"));
assert.equal(actorPlan(actors,[],current,checked,options).text,"");
checked.delete(npcs[0].id);
assert.equal(plan({scope:1}).text,"");
assert.match(plan({scope:1}).problem,/Check a visible NPC/);
assert.equal(plan({scope:1,format:2}).text,"");
checked.clear();
assert.equal(plan({scope:1}).text,"");
assert.equal(plan({scope:2}).list.split("\n").length,101);
console.log("PASS actor scope, filtered checks, empty selection, camera presets, PNG, GLB and Blender counts and resolution bounds.");
