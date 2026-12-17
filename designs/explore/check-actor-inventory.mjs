// SPDX-License-Identifier: 0BSD
// Run in a guest checkout with Node 22.16+.
import {readFile} from "node:fs/promises";
import {createHash} from "node:crypto";
import assert from "node:assert/strict";
import {eligible, generateInventory} from "./public/demo/actor-inventory.js";
const data=JSON.parse(await readFile(new URL("./public/demo/models/actor-inventory.json",import.meta.url),"utf8"));
const actors=Object.keys(data.owners).sort();
assert.equal(actors.length,99);
assert.equal(Object.keys(data.unresolved).length,2);
assert.equal(Object.keys(data.lists).length,141);
assert.equal(actors.filter(id=>data.owners[id]!==id).length,23);
assert.equal(actors.filter(id=>!data.sources[data.owners[id]].length).length,2);
function visit({id,count},depth){
  assert(data.forms[id]);
  assert(Number.isInteger(count)&&count>0);
  const list=data.lists[id];
  if(!list)return;
  assert(depth<4);
  assert(list.flags>=0&&list.flags<=7&&list.chance>=0&&list.chance<=100);
  for(const entry of list.entries)visit(entry,depth+1);
}
for(const group of Object.values(data.sources))for(const item of group)visit(item,0);
assert.equal(eligible(data.lists["00096BED"],1).length,3);
assert.equal(eligible(data.lists["00096BED"],12).length,6);
assert.deepEqual(eligible(data.lists["0003A8C6"],13).map(e=>e.level),[13]);
const preset=await generateInventory(data,"00147404",12,12);
assert.deepEqual(preset.map(e=>e.id),["0001CBDB","0013B2B1","00034049","0001519E","00015165","00147406"]);
assert.equal((await generateInventory(data,"00147404",12,1)).length,30);
assert.deepEqual(await generateInventory(data,"00092BD2",12,1),data.sources["00092BD2"]);
for(const [level,seed] of [[0,1],[1.5,1],[65536,1],[1,-1],[1,2.1],[1,4294967296]]){
  await assert.rejects(generateInventory(data,"00092BD2",level,seed),RangeError);
}
const hash=createHash("sha256");
let n=0;
for(const actor of actors){
  for(const [level,seed] of [[1,0],[12,12],[65535,4294967295],[12,1]]){
    const rows=await generateInventory(data,actor,level,seed);
    for(const row of rows)assert(data.forms[row.id]&&!data.lists[row.id]);
    hash.update(actor+"/"+level+"/"+seed+"="+rows.map(r=>r.id+"*"+r.count).join(",")+"\n");
    n++;
  }
}
const digest=hash.digest("hex");
assert.equal(digest,"96e8fb0709cbb983f183bf3202b629ea790a4d98ea3e0de3a32d2161c49cc2aa");
console.log("PASS",n,"actor previews ·",digest);
