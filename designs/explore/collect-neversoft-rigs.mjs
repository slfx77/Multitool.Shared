// SPDX-License-Identifier: 0BSD
// Project bind positions, mappings and animation header facts only. No mesh or clip payloads.
import {readFileSync, readdirSync, writeFileSync} from "node:fs";
import {join} from "node:path";
import assert from "node:assert/strict";

const [ps2, gc, output] = process.argv.slice(2);
if (!ps2 || !gc || !output) throw Error("Expected THUG2 DATAP, THAW worlds and an output JSON path.");
const target = "thps6_human.ske.ps2";
const ske = readFileSync(join(ps2,"skeletons",target));
const count = ske.readUInt32LE(8);
assert.equal(count,50);
assert.equal(ske.length,12+44*count);
const labels = new Map(readFileSync(join(ps2,"skeletons","thps6_human.txt"),"utf8")
  .trim().split(/\r?\n/).map(s=>s.match(/^(\d+)\s+(\S+)/)).filter(Boolean).map(m=>[Number(m[1]),m[2]]));
const names = Array.from({length:count},(_,i)=>ske.readUInt32LE(12+i*4));
assert.equal(new Set(names).size,count);
const vectorAdd = (a,b) => a.map((x,i)=>x+b[i]);
const rotate = (matrix,v) => matrix.map(row=>row.reduce((s,n,i)=>s+n*v[i],0));
const poses = [], joints = [];
for (let i=0;i<count;i++) {
  const offset = 12 + count*12 + 32*i;
  const parentKey = ske.readUInt32LE(12 + 4*(i+count));
  const parent = i && parentKey ? names.indexOf(parentKey) : -1;
  assert.ok(parent<i && (i===0 || parent>=0));
  const [qx,qy,qz,w,tx,ty,tz] = Array.from({length:7},(_,k)=>ske.readFloatLE(offset+k*4));
  // Ps2SkeletonFile conjugates the stored rotation before composing the parent's forward pose.
  const x=-qx,y=-qy,z=-qz;
  let matrix = [[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],
    [2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],
    [2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]];
  let position = [tx,ty,tz];
  if (parent>=0) {
    const p = poses[parent];
    position = vectorAdd(p.position,rotate(p.matrix,position));
    matrix = p.matrix.map(row=>row.map((_,k)=>row.reduce((s,n,j)=>s+n*matrix[j][k],0)));
  }
  assert.ok(position.every(Number.isFinite));
  poses.push({matrix,position});
  const label=(labels.get(i) || "Root").replace(/^Bone_/,"").replaceAll("_"," ");
  joints.push({label,parent,position:position.map(n=>+n.toFixed(3))});
}

const entries = join(gc,"Global","global_s.apk");
function describe(file) {
  const b=readFileSync(join(entries,file)), n=b.readUInt32BE(4);
  assert.equal(b.readUInt16BE(2),48);
  assert.ok(n>0 && n<=256);
  const table=at=>Array.from({length:n},(_,i)=>b.readUInt32BE(b.readUInt32BE(at)+4*i));
  const keys=table(16), parentKeys=table(20);
  assert.equal(new Set(keys).size,n);
  const mapping=keys.map(k=>names.indexOf(k));
  // The app allows absent non-root bones on this PS2 target, but a mapped bone must keep its parent.
  for(let i=0;i<n;i++){
    const p=parentKeys[i] ? keys.indexOf(parentKeys[i]) : -1;
    const to=mapping[i];
    if(p<0 || p===i) {
      if (to<0 || joints[to].parent>=0) return {file,tracks:n,error:"No matching root in the character skeleton."};
    } else if(to>=0 && (mapping[p]<0 || mapping[p]!==joints[to].parent)) {
      return {file,tracks:n,error:"The joint hierarchy differs from the character skeleton."};
    }
  }
  return {file,tracks:n,mapping};
}
const sources=readdirSync(entries).filter(x=>x.endsWith(".ske.ngc")).sort().map(describe);
const human=sources.find(s=>s.file==="thps7_human.ske.ngc");
assert.equal(human.tracks,52);
assert.deepEqual(human.mapping.flatMap((n,i)=>n<0?[i]:[]),[15,16,27,28]);
assert.equal(human.mapping[17],16);
function bank(folder,gameCube) {
  return readdirSync(folder).sort().filter(name=>name.endsWith(gameCube ? ".ska.ska.ngc" : ".ska.ps2")).map(name=>{
    const b=readFileSync(join(folder,name));
    const seconds=gameCube?b.readFloatBE(8):b.readFloatLE(8);
    const tracks=gameCube?b[13]:b.readUInt32LE(12);
    assert.ok(Number.isFinite(seconds) && seconds>=0 && tracks>0 && tracks<=256,name);
    return {name,seconds:+seconds.toFixed(3),tracks};
  });
}
const banks=[
  {name:"thps6_skater_fliptricks",clips:bank(join(ps2,"anims","thps6_skater_fliptricks"),false)},
  {name:"thps6_skater_basics",clips:bank(join(ps2,"anims","thps6_skater_basics"),false)},
  {name:"z_mainmenu.apk.ngc",clips:bank(join(gc,"worldzones","z_mainmenu","z_mainmenu.apk","anims","thps7_skaterselect"),true)}
];
assert.equal(banks[2].clips.find(c=>c.name==="pro_idle01.ska.ska.ngc").tracks,52);
console.log(sources.map(s=>s.file+"="+(s.mapping?.filter(n=>n>=0).length??"declined")).join(", "));
for(const b of banks) console.log(b.name,b.clips.length,[...new Set(b.clips.map(c=>c.tracks))]);
writeFileSync(output,JSON.stringify({target,joints,sources,banks})+"\n");
