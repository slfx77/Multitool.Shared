// SPDX-License-Identifier: 0BSD
// node check-awe-archive-dialogue.mjs <private-public> <data1.cab or packed entry directory>
import assert from "node:assert/strict";
import { createHash } from "node:crypto";
import { open, readFile, stat } from "node:fs/promises";
import { resolve } from "node:path";
import { gunzipSync, inflateRawSync, constants } from "node:zlib";
import { archiveTabs, archiveDialogue, employeeData } from "./public/demo/awe-archive-dialogue.js";

const root=resolve(process.argv[2],"demo/models"), volume=resolve(process.argv[3]);
const fixture=async name=>{
  const data=await readFile(resolve(root,name));
  return JSON.parse(name.endsWith(".gz") ? gunzipSync(data) : data);
};
const [cab,folder,cat,water,info]=await Promise.all([
  fixture("awe-cabinet/index.json.gz"),fixture("awe-folder-dialogue/employee.json.gz"),
  fixture("awe-scripts/catalog.json"),fixture("awe-archive/water.json"),stat(volume),
]);
const ids=new Set(cat.sources.find(s=>s.id==="employee").files);
const archive=employeeData(cab,cat.files.filter(f=>ids.has(f.id)));
const dialogue=archiveDialogue(structuredClone(folder),archive.dialogue);
assert.deepEqual(archiveTabs(water),["overview","records"]);
assert.deepEqual(archiveTabs(archive),["overview","records","dialogue"]);
assert.deepEqual(archiveTabs(water),["overview","records"]);
assert.equal(archive.entries.length,1440);
assert.equal(new Set(archive.entries.map(e=>e.id)).size,1440);
assert.equal(dialogue.origins.length,50);
assert.equal(Object.keys(dialogue.lines).length,1342);
assert.equal(Object.keys(dialogue.speakers).length,51);
assert.equal(Object.keys(dialogue.topics).length,160);
assert.equal(folder.origins[0],"c1l2s1.sb2");
assert.throws(()=>archiveDialogue(structuredClone(folder),{...archive.dialogue,members:[]}),/order/);
const directory=info.isDirectory();
const file=directory?null:await open(volume);
const authored=[];
let candidates=0,tables=0;

// Apply the same bounds, exact consumption and authored-line test as ScriptTableFile
// and AweDialogueCatalog to all candidate members, including the invalid save slots.
function lines(bytes) {
  if (bytes.length<2) return;
  const count=bytes.readUInt16LE(0),rows=[];
  if (count>8192) return;
  let pos=2;
  for (let i=0;i<count;i++) {
    if (pos+2>bytes.length) return;
    const n=bytes.readUInt16LE(pos);
    pos+=2;
    if(n>4096 || pos+n>bytes.length) return;
    const line=bytes.subarray(pos,pos+n).map(b=>b^0x30).toString("latin1").replace(/\n$/,"");
    rows.push(line.split("\t"));
    pos+=n;
  }
  return pos===bytes.length ? rows : undefined;
}
try {
  if (file) assert.equal(info.size,cab.volumeBytes);
  for(const e of archive.entries) {
    const m=cab.members[e.index];
    if (!/\.(sb[23t]|sd2)$|dialogue\.txt$/i.test(m.path)) continue;
    candidates++;
    assert.match(m.path,/\.sb2$/i);
    const packed=directory ? await readFile(resolve(volume,String(e.index))) : Buffer.alloc(m.stored);
    if (file && m.stored) assert.equal((await file.read(packed,0,m.stored,m.offset)).bytesRead,m.stored);
    assert.equal(createHash("sha256").update(packed).digest("hex"),m.digest,m.path);
    const blocks=[];
    for(let i=0;m.compressed && i<packed.length;) {
      const n=packed.readUInt16LE(i);
      i+=2;
      assert.ok(n && i+n<=packed.length);
      blocks.push(inflateRawSync(packed.subarray(i,i+n),{finishFlush:constants.Z_SYNC_FLUSH}));
      i+=n;
    }
    const bytes=m.compressed ? Buffer.concat(blocks) : packed;
    assert.equal(bytes.length,m.size);
    if (e.bytes) {
      const original=await readFile(resolve(root,"awe-scripts",e.bytes));
      assert.ok(bytes.equals(gunzipSync(original)),m.path);
    }
    const rows=lines(bytes);
    if(!rows)continue;
    tables++;
    const first=rows[0]||[];
    const hasLines=first[0]==="Scene" && first[1]?.startsWith("Conver.") ? rows.length>1 :
      first.length>=11 && /^\d{3}$/.test(first[0]) && first[1] && first[2] && first[3];
    if(hasLines){
      assert.ok(e.bytes,m.path);
      authored.push(m.path);
    }
  }
} finally { await file?.close(); }
assert.equal(candidates,321);
assert.deepEqual(authored,dialogue.origins);
assert.deepEqual(archive.overview.groups[0].rows.map(r=>r.value),[tables-authored.length,authored.length]);
const byId=new Map(archive.entries.map(e=>[e.id,e]));
for(const line of Object.values(dialogue.lines)){
  const topic=dialogue.topics[line.topic],entry=byId.get(line.source.recordId);
  assert.equal(entry.originalPath,line.source.path);
  assert.equal(topic.recordId,entry.id);
  assert.equal(line.source.module,archive.path);
  assert.equal(topic.voicePane,false);
  assert.equal(line.source.supportsVoice,false);
}
for(const tree of Object.values(dialogue.trees)){
  const files=new Set();
  function walk(n) {
    if(n.editorId?.startsWith("records/")){
      assert.equal(n.name,byId.get(n.editorId).originalPath);
      files.add(n.name);
    }
    n.children?.forEach(walk);
  }
  walk(tree);
  assert.equal(files.size,50);
}
console.log("Verified 321 cabinet candidates, 170 script tables, 50 dialogue tables, 160 topics and 1,342 lines.");
