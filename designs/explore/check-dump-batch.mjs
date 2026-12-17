// SPDX-License-Identifier: 0BSD
// Validate the actual fixtures and, when supplied, the six stored ZIPs from the browser checks.
import {readFileSync} from "node:fs";
import {join} from "node:path";
import {gunzipSync} from "node:zlib";
import {createHash} from "node:crypto";
import assert from "node:assert/strict";

const [root,outputs]=process.argv.slice(2);
assert(root,"check-dump-batch.mjs <private-public> [browser-downloads]");
const read=name=>readFileSync(join(root,"demo","models",name));
const hash=data=>createHash("sha256").update(data).digest("hex");
const index=JSON.parse(read("batch-dumps.json"));
const reports=JSON.parse(read("reports/catalog.json"));
const carver=JSON.parse(read("bethesda-files/catalog.json"));
const materials=new Map();
const readable=[];
for(const file of index.files){
  const bytes=read("bethesda-files/"+file.source).subarray(0,file.size);
  assert.equal(hash(bytes),file.sha256);
  const name=file.name.slice(0,-4);
  if(file.name==="NewVegas-Incomplete.dmp"){
    assert(file.textures.some(t=>t.offset+t.length>file.size));
    continue;
  }
  readable.push(file);
  for(const t of file.textures){
    const image=bytes.subarray(t.offset,t.offset+t.length);
    assert.equal(hash(image),t.sha256);
    assert.equal(image.subarray(0,4).toString(),"DDS ");
    assert(t.name.endsWith(".dds"));
    materials.set(name+"/"+t.name,image);
    if(file.report==="mixed"){
      const region=carver.find(d=>d.id==="mixed").coverage.regions.find(r=>r.filename===t.name);
      assert.equal(region.offset,t.offset);
      assert.equal(region.length,t.length);
      assert(!region.previewOnly);
    }
  }
  if(!file.report)continue;
  assert.equal(file.reportCount,reports[file.report].length);
  for(const r of reports[file.report]){
    const data=gunzipSync(read("reports/"+r.path));
    assert.equal(hash(data),r.sha256);
    materials.set(name+"/reports/"+r.name,data);
  }
}
assert.equal(readable.length,3);
assert.equal(materials.size,11);
console.log("PASS three readable dumps, four DDS regions, seven original reports and the incomplete sample.");

function unzip(name){
  const bytes=readFileSync(join(outputs,"bd-"+name+".zip")),items=new Map();
  let i=0;
  while(bytes.readUInt32LE(i)===0x04034b50){
    assert.equal(bytes.readUInt16LE(i+8),0);
    const size=bytes.readUInt32LE(i+18),n=bytes.readUInt16LE(i+26),extra=bytes.readUInt16LE(i+28);
    const file=bytes.subarray(i+30,i+30+n).toString();
    assert(!items.has(file));
    assert(!/\.(wav|ogg|dmp)$/i.test(file));
    i+=30+n+extra;
    items.set(file,bytes.subarray(i,i+size));
    i+=size;
  }
  assert.equal(bytes.readUInt32LE(i),0x02014b50);
  assert.equal(bytes.readUInt16LE(bytes.length-12),items.size);
  return items;
}
if(outputs){
  const full=unzip("full");
  assert.equal(full.size,20);
  for(const [path,source] of materials)assert(source.equals(full.get(path)),path);
  for(const file of readable){
    const path=file.name.slice(0,-4)+"/";
    const lines=file.textures.map(t=>[t.name,t.offset,t.length].join(","));
    assert.equal(full.get(path+"extraction.csv").toString(),["File,Offset,Bytes",...lines,""].join("\n"));
    assert(full.get(path+"log.txt").toString().startsWith(file.name));
  }
  assert.equal(JSON.parse(full.get("settings.json")).loadOrder.length,3);
  const csv=full.get("comparison.csv").toString().trim().split("\n");
  assert.deepEqual(csv.slice(1),readable.flatMap(f=>f.textures.map(t=>[f.name,t.name,t.sha256].join(","))));
  assert.equal(full.get("comparison/index.html").toString().match(/<td>Present/g).length,4);
  const skipped=unzip("skip");
  assert.equal(skipped.size,3);
  assert(skipped.get("comparison.csv").equals(full.get("comparison.csv")));
  assert.deepEqual([...unzip("no-dds").keys()],["settings.json"]);
  const partial=unzip("partial"),failure=unzip("service"),retry=unzip("retry");
  assert(![...partial.keys()].some(p=>p.includes("Incomplete")));
  assert(!partial.get("comparison.csv").toString().includes("Incomplete"));
  assert.deepEqual(JSON.parse(partial.get("settings.json")).dumps.map(r=>r.status),["Complete","Failed","Complete"]);
  assert(![...failure.keys()].some(p=>p.startsWith("NewVegas-Review/")));
  assert(failure.has("NewVegas-Hair/eyebrow_s.dds"));
  assert(!failure.has("comparison.csv"));
  assert(retry.has("NewVegas-Review/reports/summary.txt"));
  console.log("PASS six ZIPs, byte-for-byte textures and reports, comparison order, filtering, skip, partial failure and retry.");
}
