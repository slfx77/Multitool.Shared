// SPDX-License-Identifier: 0BSD
// node check-awe-rooms.mjs [public-directory]
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import { resolve } from "node:path";
import { inflateSync, crc32 } from "node:zlib";
import { orderedBodies, roomPng, roomPixels, roomPlan } from "./public/demo/awe-room.js";

const root = resolve(process.argv[2] || "public","demo/models");
const json = async path => JSON.parse(await readFile(path, "utf8"));
const signal = new AbortController().signal;
const png = async blob => {
  const bytes = Buffer.from(await blob.arrayBuffer());
  const w = bytes.readUInt32BE(16), h = bytes.readUInt32BE(20);
  const compressed = [];
  for (let i = 8; i < bytes.length;) {
    const length = bytes.readUInt32BE(i);
    assert.equal(crc32(bytes.subarray(i+4,i+8+length)), bytes.readUInt32BE(i+8+length));
    if (bytes.toString("ascii", i+4, i+8) === "IDAT") compressed.push(bytes.subarray(i+8,i+8+length));
    i += length+12;
  }
  const raw = inflateSync(Buffer.concat(compressed)), pixels = Buffer.alloc(w*h*4);
  assert.equal(raw.length, (4*w+1)*h);
  for (let y=0; y<h; y++) {
    const i = y*(w*4+1);
    assert.equal(raw[i],0);
    raw.copy(pixels,y*w*4,i+1,i+1+w*4);
  }
  return { w, h, pixels };
};
let matched = 0, changed = 0;
for (const lights of [true,false]) {
  const dir = resolve(root,lights ? "awe-chapters" : "awe-worlds");
  const chapters = lights ? (await json(resolve(dir,"chapters.json"))).chapters : [];
  const rooms = [];
  for (const world of await json(resolve(dir,"catalog.json"))) {
    if (world.kind !== "scene") continue;
    const folder = resolve(dir,world.id), model = await json(resolve(folder,"scene.json"));
    rooms.push({world,model});
    const load = async file => new Blob([await readFile(resolve(folder,file))]);
    const expected = await roomPixels(await load("room.png"), signal);
    const image = async state => png(await roomPng(model,state,load,signal));
    const { w,h,pixels } = await image({});
    assert.deepEqual([w,h],[model.width,model.height]);
    const mismatch = pixels.findIndex((v,i) => v !== expected.data[i]);
    assert.equal(mismatch,-1,world.path + " channel " + mismatch + " got " + pixels[mismatch] + " expected " + expected.data[mismatch]);
    matched++;
    const hidden = new Set(model.layers.map(l => l.offset));
    assert.ok((await image({hidden,background:false,grid:model.grids[0]})).pixels.every(v => v === 0));
    if (model.layers.length>1 && !(await image({reverse:true})).pixels.equals(pixels)) changed++;
    if (model.background) {
      const back = await roomPixels(await load("background.png"),signal);
      // A transparent source leaves the cleared destination untouched, including its invisible RGB.
      for (let i=0; i<back.data.length; i+=4) if (!back.data[i+3]) back.data.fill(0,i,i+3);
      assert.ok((await image({hidden})).pixels.equals(back.data));
    }
  }
  for (const [format,n] of Object.entries(lights ? {png:16,txt:18,json:18,grids:3} : {png:2,txt:2,json:2,grids:1})) {
    const { files,skipped } = roomPlan(rooms,chapters,format,true);
    assert.equal(files.length,n);
    assert.equal(skipped.length,format==="grids" ? (lights?15:1) : (lights && format==="png"?2:0));
    assert.equal(new Set(files.map(f=>f.name)).size,n);
    for (const file of files) {
      assert.match(file.name,/^scenes\//);
      if (file.input) await readFile(resolve(dir,file.input));
    }
    if (format==="grids" && !lights) assert.equal(files[0].name,"scenes/c1l5s1.grid0.png");
  }
}
assert.deepEqual(orderedBodies({layers:[3,1,2].map(offset=>({image:"a",offset,depth:1}))},{reverse:true}).map(l=>l.offset),[1,2,3]);
assert.equal(matched,17);
assert.ok(changed);
console.log("PASS",matched,"native room PNGs match every channel,",changed,"change at reversed depth. Empty, grid, batch paths and report checks passed.");
