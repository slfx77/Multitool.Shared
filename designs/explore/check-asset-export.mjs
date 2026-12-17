// SPDX-License-Identifier: 0BSD
// node check-asset-export.mjs [private-public-directory]
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { createHash } from "node:crypto";
import { join } from "node:path";
import { gunzipSync } from "node:zlib";
import { mixedOutputs, texturePlan } from "./public/boards/assets/export-plan.js";
import { textureLevels, decodeLevel } from "./public/demo/dds-ati2.js";

globalThis.location = new URL("https://localhost/boards/assets/?app=bethesda");
const { assets, folders } = await import("./public/boards/assets/catalog.js");
const config = {folders:true, archives:true, mips:true, atlas:true, start:0.5, end:3.75};
const formats = new Map([["Mesh","Blender"],["Audio","FLAC"],["Image","DDS"],["Video","MP4"],["Texture","PNG"]]);
const checked = new Set(["models"]);
const selection = assets.filter(a => !["monument","wasteland","bison"].includes(a.id));
const plan = (files, changes = {}) => mixedOutputs(files,folders,checked,formats,{...config,...changes});
const expanded = plan(selection);
assert.equal(expanded.length,7);
assert.equal(expanded.filter(x=>x.path.endsWith(".blend")).length,3);
assert.equal(expanded.find(x=>x.path.endsWith(".png")).detail, "PNG · Separate mip levels · Atlas");
assert.ok(expanded.some(x=>x.path.endsWith("Doc Mitchell.flac")));
assert.ok(expanded.every(x=>!x.conflict));
const kept = plan(selection, {archives:false});
assert.equal(kept.length,5);
assert.equal(kept.filter(x=>x.path==="Fallout - Meshes.bsa").length,1);
assert.ok(!kept.some(x=>x.path.endsWith(".blend")));
assert.equal(plan(assets.filter(a=>a.kind==="Video"))[0].detail,"MP4 · Excerpt 0.5–3.75 s");
assert.ok(plan(assets,{folders:false}).some(x=>x.path==="mojave-640.dds"));
formats.set("Audio","MP3");
assert.ok(plan(selection,{folders:false}).some(x=>x.path==="Doc Mitchell.mp3"));
formats.set("Texture","Original");
assert.equal(plan(assets.filter(a=>a.id==="freeside"))[0].detail,"Original");
const copy = {...assets[0], path:"other", name:assets[0].name.toUpperCase()};
assert.equal(plan([assets[0],copy],{folders:false})[1].conflict,true);
assert.equal(plan([assets[0],copy])[1].conflict,false);
assert.equal(plan([]).length,0);
assert.deepEqual(texturePlan("a.ddx",9,"Original",true,true),["a.ddx"]);
assert.deepEqual(texturePlan("b.dds",1,"PNG",true,true),["b.png"]);
assert.deepEqual(texturePlan("c.ddx",2,"DDS",true,true),["c.dds","c_mip00.dds","c_mip01.dds","c_atlas.dds"]);
console.log("Mixed plans, retained archives, clip timing, collisions and single-level textures passed.");

if (process.argv[2]) {
  const base = join(process.argv[2],"demo","models","bethesda-archives");
  const index = JSON.parse(readFileSync(join(base,"index.json")));
  const pack = gunzipSync(readFileSync(join(base,"assets.gz")));
  assert.equal(pack.length,index.length);
  assert.equal(createHash("sha256").update(pack).digest("hex"),index.sha256.toLowerCase());
  let surfaces=0, scripts=0, levels=0, expandedFiles=0, members=0;
  for (const source of index.sources) {
    const paths = new Set();
    for (const member of source.files) {
      members++;
      assert.ok(member.start>=0 && member.start+member.length<=pack.length);
      if (member.source) {
        assert.ok(member.listing);
        scripts++;
      }
      if (!member.texture && !member.ddsLength) continue;
      surfaces++;
      const start = member.ddsLength ? member.ddsStart : member.start;
      const dds = pack.subarray(start,start+(member.ddsLength || member.length));
      const chain = textureLevels(dds);
      assert.equal(chain.length,member.texture?.mips ?? dds.readUInt32LE(28));
      for (const level of chain) {
        const rgba = decodeLevel(level);
        assert.equal(rgba.length,level.width*level.height*4);
        levels++;
      }
      for (const format of ["DDS","PNG"]) {
        const files = texturePlan(member.name,chain.length,format,true,true);
        assert.equal(files.length,chain.length === 1 ? 1 : chain.length+2);
        for (const name of files) {
          const key = (member.folder+"/"+name).toLowerCase();
          assert.ok(!paths.has(key));
          paths.add(key);
        }
        if (format === "PNG") expandedFiles += files.length;
      }
    }
  }
  assert.deepEqual([members,surfaces,scripts,levels,expandedFiles],[182,9,4,77,91]);
  console.log(index.sources.length,"archives,",members,"members,",levels,"decoded mip levels,",expandedFiles,"texture paths per format.");
}
