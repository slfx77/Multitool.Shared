// SPDX-License-Identifier: 0BSD
// node check-hash-sessions.mjs [private-site-public-directory]
import assert from "node:assert/strict";
import {readFile} from "node:fs/promises";
import {resolve} from "node:path";
import {canonical, membership, readSession, saveSession, reviewQueue, pendingMatches, candidateFile, differences} from "./public/demo/neversoft-review-session.js";

const root = resolve(process.argv[2] || "public","demo/models/neversoft-files");
const index = await readFile(resolve(root,"known-keys.bin"));
const known = membership(index.buffer.slice(index.byteOffset,index.byteOffset + index.length));
const {hashes} = JSON.parse(await readFile(resolve(root,"review_candidates.json")));
const aliases = new Map(Object.entries(hashes).map(([key,row]) => [key,new Set(row.candidates.map(c=>c.name))]));
let last = -1;
for (let i=0;i<index.length;i+=4) {
  const key = index.readUInt32LE(i);
  assert.ok(key > last && known(key));
  if (key > last + 1) assert.ok(!known(key-1));
  last = key;
}
for (const key in hashes) assert.equal(known(key),false);
const knownKey = canonical(index.readUInt32LE(0).toString(16));
const hash = "0x8EBB0ED8";
const name = [...aliases.get(hash)][0];
const items = [hash,knownKey,"f058c537","0X97E867F9"].map(raw => ({raw,key:canonical(raw)}));
const source = {mode:"local",digest:"example",practice:false,aliases,known,items,rows:new Map(items.map(row=>[row.key,row])),
  folders:["t2","t2/equipsel.pre"],path:"custom.json"};
const initial = reviewQueue(items,new Map(),known);
assert.deepEqual(initial.resolved,[items[1]]);
assert.deepEqual(initial.pending,[items[0],items[2],items[3]]);
const state = {Confirmed:{f058c537:"confirmed"},Skipped:[hash],CurrentHash:"0X97E867F9",BuildsDir:"t2/equipsel.pre",CandidatesPath:"custom.json"};
const result = readSession(source,state);
assert.equal(result.pending.length,1);
assert.equal(result.scope,state.BuildsDir);
const saved = saveSession(source,result.answers,result.pending[result.index],result.scope);
assert.deepEqual(saved,{...state,ReviewMode:"local",CandidatesSha256:"example"});
assert.deepEqual(readSession(source,saved),result);
const before = new Map([[hash,"pending name"],[items[3].key,null]]);
assert.equal(differences(before,result.answers).length,3);
assert.deepEqual(differences(result.answers,result.answers),[]);
assert.equal(readSession(source,{...state,BuildsDir:"D:\\retail"}).scope,null);
assert.equal(readSession(source,{...state,CurrentHash:hash}).index,0);
assert.equal(readSession(source,{...state,Skipped:[hash,items[3].key]}).pending.length,0);
for (const bad of [null,[],{Skipped:[hash,"8ebb0ed8"]},{Skipped:["0xf058c537"]},{Confirmed:{[hash]:name},Skipped:[]},
  {Skipped:["zz"]},{Confirmed:{f058c537:""}},{CurrentHash:"123"},{ReviewMode:"cd"},{CandidatesSha256:"other"}])
  assert.throws(()=>readSession(source,bad==null||Array.isArray(bad)?bad:{...saved,...bad}));
assert.equal(readSession({...source,practice:true},{...saved,Confirmed:{[hash]:name},Skipped:[]}).answers.get(hash),name);
console.log("PASS",index.length/4,"known keys, gaps, all",aliases.size,"unresolved samples, desktop session, raw key spelling, resume, conflicts and practice isolation.");

const selectable=[
  {key:hash,type:"texture",files:["first","Second.PSX"],candidates:[{name:"globe"},{name:"Alternate"}]},
  {key:knownKey,type:"mesh",files:[],candidates:[]},
  {key:"0xF058C537",type:"texture",files:[],candidates:[]},
  {key:"0x97E867F9",type:"mesh",files:["Barrel.psx"],candidates:[]}
];
const undecided=reviewQueue(selectable,new Map([["0xF058C537",null]]),known).pending;
assert.deepEqual(undecided,[selectable[0],selectable[3]]);
assert.equal(pendingMatches(undecided,"  SECOND.psx ")[0],selectable[0]);
assert.equal(pendingMatches(undecided,"ALTERNATE")[0],selectable[0]);
assert.equal(pendingMatches(undecided,"97e8","Mesh")[0],selectable[3]);
assert.deepEqual(pendingMatches(undecided,"barrel","texture"),[]);
assert.deepEqual(pendingMatches(undecided,""),undecided);
console.log("PASS pending queue search across keys, names and all file paths, type filters, exclusion and order.");

const input=String.raw`{"metadata":{"hashes":"unused"},"hashes":{"A1":{"files":["b\"}arrel.psx"]},"23":{"candidates":[]},"0xA0":{},"\u0032":{}},"notes":[{"11":4}]}`;
assert.deepEqual(candidateFile(input).order,["A1","23","0xA0","2"]);
assert.throws(()=>candidateFile('{"hashes":{"23":{},"23":{}}}'));
assert.throws(()=>candidateFile('{"hashes":{},"hashes":{}}'));
console.log("PASS digit-only keys stay in source order, including escaped names and nested metadata.");
