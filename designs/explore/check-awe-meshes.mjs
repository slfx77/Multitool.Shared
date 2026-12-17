// SPDX-License-Identifier: 0BSD
import fs from "node:fs";
import z from "node:zlib";
import crypto from "node:crypto";
import assert from "node:assert/strict";
import {resolve} from "node:path";

const base=resolve(process.argv[2]||"public", "demo/models")+"/";
const records=JSON.parse(fs.readFileSync(base+"awe-actors/catalog.json")).sources.find(s=>s.id==="jimmy-negatron").actors;
const media=JSON.parse(fs.readFileSync(base+"awe-actor-art/index.json")).sources["jimmy-negatron"];
const read=path=>z.gunzipSync(fs.readFileSync(base+path));
const digest=b=>crypto.createHash("sha256").update(b).digest("hex");
let images=0,animated=0;const models=new Set(),names=new Set();
for(const r of records){
 const path=r.artPath.toLowerCase();
 if(models.has(path))continue;
 models.add(path);
 const entry=media[path], original=read("awe-actors/"+r.bytes), glb=read("awe-actor-art/"+entry.model);
 assert.equal(original.length,r.size);
 assert.equal(digest(original),r.sha256);
 assert.equal(entry.sourceSha256,r.sha256);
 assert.equal(glb.length,entry.modelBytes);
 assert.equal(digest(glb),entry.modelSha256);
 const end=20+glb.readUInt32LE(12),data=JSON.parse(glb.subarray(20,end));
 const clips=data.extras?.multitoolMatrixAnimations?.clips || data.animations || [];
 assert.equal(clips.length,entry.animationCount,path);
 if(clips.length){
   animated++;
   const idle=entry.idlePath?.split("/").pop().replace(/\.grn$/i,"");
   assert(idle&&clips.some(clip=>clip.name===idle),path+" has no matching companion clip");
 }else assert(!entry.idlePath,path+" should only offer the rest pose");
 for(const [i,im] of (data.images||[]).entries()){
   assert.equal(im.mimeType,"image/png");
   const range=data.bufferViews[im.bufferView], offset=end+8+(range.byteOffset||0);
   const png=glb.subarray(offset,offset+range.byteLength);
   assert.equal(png.length,range.byteLength);
   assert.equal(png.readUInt32BE(0),0x89504e47);
   const name=path.split("/").pop()+"/"+(i+1)+"-"+(im.name||"texture").replace(/[\\/:*?"<>|]/g,"_").replace(/\.png$/i,"")+".png";
   assert.ok(!names.has(name.toLowerCase()));names.add(name.toLowerCase());images++;
 }
}
assert.equal(models.size,13);
assert.equal(images,13);
assert.equal(animated,2);
console.log(models.size,"GRN/GLB pairs with matching sizes and SHA256,",images,"embedded PNGs,",animated,"animated models.");
