// SPDX-License-Identifier: 0BSD
// Run against the private source folder after generating the overlap headers.
import { readFileSync } from "node:fs";
import assert from "node:assert/strict";
import { join } from "node:path";
import { resolveOrder } from "./public/demo/load-order.js";
import { overlaps, overlapCsv, ownExamples } from "./public/demo/load-order-review.js";

const data = JSON.parse(readFileSync(join(process.argv[2],"demo/models/bethesda-files/load-order.json")));
const base="FalloutNV.esm", names=data.plugins.map(p=>p.file);
const hex=i=>i.toString(16).padStart(2,"0");
assert.equal(names.length,10);
for(const p of data.plugins)assert.deepEqual(p.masters,p.file===base?[]:[base]);
let orders=0;
for(const primary of names){
  const others=names.filter(n=>n!==primary);
  for(let mask=0;mask<2**others.length;mask++){
    const subset=others.filter((_,i)=>mask & 1<<i);
    for(const files of [subset,subset.toReversed()]){
      const result=resolveOrder(data,{primary,files});
      orders++;
      if(files.indexOf(base)>0){assert(result.error);continue;}
      const expected=files[0]===base?[base,primary,...files.slice(1)]:[primary,...files];
      assert.deepEqual(result.order,expected);
      assert.deepEqual(result.missing,expected.includes(base)?[]:[base]);
      const groups=data.overlaps.filter(g=>g.files.filter(f=>expected.includes(f)).length>1);
      assert.equal(result.overlap,groups.reduce((n,g)=>n+g.records.length,0));
      if(!result.overlap || mask%41!==0)continue;
      const byId=new Map(overlaps(data,result).map(r=>[r.id,r]));
      assert.equal(byId.size,result.overlap);
      for(const g of groups){
        const writers=expected.filter(f=>g.files.includes(f));
        for(const r of g.records){
          const entry=byId.get((result.missing.length && parseInt(r.local,16)>=0x800?hex(expected.length):"00")+r.local);
          assert.equal(entry.winner,writers.at(-1));
          assert.equal(entry.status,g.deleted.includes(writers.at(-1))?"Set":"Clear");
          assert.equal(entry.type,r.type);
          for(const [i,file] of writers.entries()){
            const v=entry.versions[i];
            assert.equal(v.slot,hex(expected.indexOf(file)));
            assert.equal(v.file,file);
            assert.equal(v.offset,r.versions[g.files.indexOf(file)].offset);
          }
        }
      }
    }
  }
}
const resolve=(...files)=>overlaps(data,resolveOrder(data,{primary:base,files}));
const files=["DeadMoney.esm","HonestHearts.esm","OldWorldBlues.esm"];
const selected=resolve(...files);
assert.equal(selected.length,619);
assert.equal(selected.filter(r=>r.status==="Set").length,62);
const gallery=overlaps(data,resolveOrder(data,{primary:"GunRunnersArsenal.esm",files:[base,...files]}));
assert.equal(gallery.length,670);
assert.equal(gallery.filter(r=>r.status==="Set").length,62);
assert.equal(gallery.find(r=>r.id==="00029FB1").status,"Set");
assert.equal(selected.find(r=>r.id==="00029FB1").status,"Set");
assert.equal(resolve(...files.toReversed()).find(r=>r.id==="00029FB1").status,"Clear");
assert.equal(selected.find(r=>r.id==="00029FB1").editor,"NVDLC03MaleUniquePlayersBrain");
assert.equal(resolve(...files.toReversed()).find(r=>r.id==="00029FB1").editor,"NVDLC01FemaleUnqueNoDialogue");
const all=resolve(...names.slice(1));
assert.equal(all.length,780);
assert.equal(all.filter(r=>r.status==="Set").length,68);
assert.equal(new Set(all.map(r=>r.id)).size,780);
const csv=overlapCsv(all).trimEnd().split("\r\n");
assert.equal(csv.length,2105);
assert.equal(csv.filter(l=>l.split(",").at(-2)==="true").length,780);
assert.equal(csv.filter(l=>l.includes(",Set,")).length,137);
assert(resolveOrder(data,{primary:base,files:[base]}).error);
assert(resolveOrder(data,{primary:base,files:["NewVegas-Review.dmp"]}).error);
assert(!overlaps(data,resolveOrder(data,{primary:null,files})).length);
assert(!overlaps(data,resolveOrder(data,{primary:"NewVegas-Review.dmp",files})).length);
console.log("PASS",orders,"order checks, all 780 overlapping IDs, 68 last headers with the Deleted flag and 2104 CSV rows.");

const mapped=names=>ownExamples(data,resolveOrder(data,{primary:base,files:names})).map(r=>[r.editor,r.stored,r.mapped]);
assert.deepEqual(mapped(files),[["NVDLC01DecoRug02","0100E79F","0100E79F"],["NVDLC03PaperStack01","0100E79F","0300E79F"]]);
assert.deepEqual(mapped(files.toReversed()),[["NVDLC03PaperStack01","0100E79F","0100E79F"],["NVDLC01DecoRug02","0100E79F","0300E79F"]]);
const upTwice=[files[2],files[0],files[1]];
assert.deepEqual(mapped(upTwice).map(r=>r[2]),["0100E79F","0200E79F"]);
assert.equal(resolve(...upTwice).find(r=>r.id==="00029FB1").status,"Clear");
assert(!all.some(r=>r.local==="00E79F"));
assert.deepEqual(selected.find(r=>r.id==="00029FB1").versions.map(v=>v.flags),[0,0,32]);
assert.deepEqual(selected.find(r=>r.id==="001556EE").versions.map(v=>v.onam),[false,true]);
const noBase=resolveOrder(data,{primary:files[0],files:files.slice(1)});
assert(noBase.examples.some(r=>r.id==="000000C8"));
assert(overlaps(data,noBase).some(r=>r.id==="03029FB1"));
console.log("PASS two file-local 0100E79F definitions, 00029FB1 flags, ONAM and reserved IDs.");
