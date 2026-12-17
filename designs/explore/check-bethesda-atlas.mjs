// SPDX-License-Identifier: 0BSD
// node check-bethesda-atlas.mjs <private public directory>
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import { resolve } from "node:path";
import { inflateSync, crc32 } from "node:zlib";
import { mapCategories, roomView, zoomAbout, zoomStep, mapHit, interiorLabels } from "./public/demo/bethesda-map-camera.js";

const root = resolve(process.argv[2], "demo/models/bethesda-world");
const read = name => readFile(resolve(root, name));
const { worlds, main, cells, objects } = JSON.parse(await read("catalog.json"));
const colors = JSON.parse(await readFile(new URL("./public/demo/models/world-category-colors.json", import.meta.url)));
const byCell = new Map(cells.map(c => [c[0], c]));
const corrections = JSON.parse(await readFile(new URL("./public/demo/models/new-vegas-map-categories.json", import.meta.url)));
const names = Object.keys(colors);
const expected = new Map();
for (const [category, ids] of Object.entries(corrections)) {
  assert(names.includes(category));
  for (const id of ids) {
    assert(!expected.has(id));
    expected.set(id,category);
  }
}
const used = new Set(), seen = new Map();
function verifyCategory(id, initial, category) {
  if (expected.has(id)) used.add(id);
  assert.equal(category, expected.get(id) || initial);
  if (seen.has(id)) assert.equal(category, seen.get(id));
  seen.set(id,category);
}
const resolveCategories = mapCategories(corrections, colors);
const original = new Map(Object.values(objects).flat().map(o => [o[0],o[7]]));
resolveCategories.catalog(objects);
for (const rows of Object.values(objects)) {
  for (const row of rows) {
    verifyCategory(parseInt(row[0],16), original.get(row[0]), row[7]);
    if (row[2]==="ACTI") assert.equal(row[7],"Activator");
  }
}
assert.equal(objects["001206D8"].find(o=>o[0]==="00153FC7")[7], "Activator");
assert.equal(byCell.size, 30497);
assert.equal(cells.filter(c => c[5]).length, 388);
assert.equal(worlds.length, 14);
assert.equal(Object.keys(colors).length, 22);
assert(cells.every(c => c[5] || worlds.some(w => w.id === c[6])));
for (const [id, rows] of Object.entries(objects)) {
  assert(byCell.has(id));
  for (const row of rows) assert.equal(row.length, 8);
}

// Read the noninterlaced, eight-bit private fixtures. The blue channel marks valid elevation samples.
async function png(file, width, height, decode) {
  const bytes = await read(file);
  assert.equal(bytes.readUInt32BE(16), width, file);
  assert.equal(bytes.readUInt32BE(20), height, file);
  assert.equal(bytes[24], 8);
  assert.equal(bytes[28], 0);
  const channels = { 0: 1, 2: 3, 6: 4 }[bytes[25]];
  assert(channels);
  const blocks = [];
  for (let p = 8; p < bytes.length;) {
    const end = p + 8 + bytes.readUInt32BE(p);
    assert.equal(crc32(bytes.subarray(p + 4, end)), bytes.readUInt32BE(end));
    if (bytes.toString("ascii", p + 4, p + 8) === "IDAT") blocks.push(bytes.subarray(p + 8, end));
    p = end + 4;
  }
  const data = inflateSync(Buffer.concat(blocks)), stride = width * channels;
  assert.equal(data.length, (stride + 1) * height);
  if (!decode) return;
  assert.equal(channels, 3);
  const pixels = Buffer.alloc(stride * height);
  for (let y = 0, p = 0, i = 0; y < height; y++) {
    const filter = data[p++];
    assert(filter < 5);
    for (let x = 0; x < stride; x++, i++) {
      const left = x >= channels ? pixels[i - channels] : 0;
      const up = y ? pixels[i - stride] : 0;
      const diag = x >= channels && y ? pixels[i - stride - channels] : 0;
      const a = Math.abs(up - diag), b = Math.abs(left - diag), c = Math.abs(up + left - diag * 2);
      const paeth = a <= b && a <= c ? left : b <= c ? up : diag;
      pixels[i] = data[p++] + [0, left, up, (left + up) >> 1, paeth][filter];
    }
  }
  return pixels;
}
await png("markers.png", 1440, 96);
let terrain = 0, triangles = 0, references = 0, markers = 0, sharedOrigins = 0, covered = 0;
for (const w of worlds) {
  const own = cells.filter(c => c[6] === w.id);
  assert(own.length && own.every(c => Number.isInteger(c[3]) && Number.isInteger(c[4])));
  const grid = new Map();
  for (const c of own) {
    const key = c[3] + "," + c[4];
    if (grid.has(key)) { assert.equal(key, "0,0"); sharedOrigins++; }
    grid.set(key, c[0]);
  }
  if (w.id === main) {
    assert.equal(grid.get("0,0"), "000DDF5B");
    assert.equal(grid.get("-3,3"), "000DACAA");
    assert.equal(byCell.get("000846EA")[7], 6060);
  }
  if (w.sampledObjects) {
    const bytes = await read(w.id + "-references.bin");
    assert.equal(bytes.length, 18 * w.sampledObjects, w.editor);
    const points = new DataView(Uint8Array.from(bytes).buffer);
    resolveCategories.points(points);
    for (let i = 0; i < bytes.length; i += 18) {
      verifyCategory(bytes.readUInt32LE(i+12), names[bytes[i+16]], names[points.getUint8(i+16)]);
      assert(bytes[i + 16] < Object.keys(colors).length && bytes[i + 17] <= 1);
      references++;
    }
  }
  for (const m of w.marks) {
    assert(m[5] >= 0 && m[5] < 15);
    markers++;
  }
  if (!w.bounds) continue;
  const [x0, x1, y0, y1] = w.bounds, width = (x1 + 1 - x0) * 8, height = (y1 + 1 - y0) * 8;
  const land = await png(w.id + "-land.png", width, height, true);
  for (const layer of ["vertex", "regions", "textures", "nav"]) await png(w.id + "-" + layer + ".png", width, height);
  // A cell gets eight by eight pixels, with the north row first. Its mesh samples both edges.
  for (const c of own) {
    const x = c[3], y = c[4];
    if (x < x0 || x > x1 || y < y0 || y > y1) continue;
    const left = (x - x0) * 8, top = (y1 - y) * 8;
    assert(left >= 0 && top >= 0 && left + 8 <= width && top + 8 <= height);
    if (c[0] === "000DACAA" || c[0] === "000DDF5B") {
      for (let i = 0; i <= 8; i++) for (let j = 0; j <= 8; j++) {
        assert(land[2 + 3 * (Math.min(top+j,height-1)*width + Math.min(left+i,width-1))] > 0);
      }
    }
    covered++;
  }
  const nx = Math.min(width, 256), ny = Math.min(height, 256);
  const valid = (x,y) => land[2 + 3 * (Math.min(height - 1, Math.floor(y * height / ny)) * width +
      Math.min(width - 1, Math.floor(x * width / nx)))] !== 0;
  let faces = 0;
  for (let y = 0; y < ny; y++) for (let x = 0; x < nx; x++) {
    if (valid(x + 1,y) && valid(x,y + 1)) faces += Number(valid(x,y)) + Number(valid(x + 1,y + 1));
  }
  assert(faces > 0, w.editor);
  triangles += faces;
  terrain++;
  if (w.id === main) assert.deepEqual([width, height, w.marks.length], [1024, 1032, 186]);
}
assert.equal(used.size, expected.size);
assert.equal(seen.size, 74537);
assert.equal(seen.get(0x000EAC83), "Activator");
console.log("Filter checks", {placements:seen.size, corrected:used.size});
assert.equal(terrain, 12);
assert.equal(sharedOrigins, 13);
assert.equal(byCell.get("001206D8")[5], 1);
assert(objects["001206D8"].length > 0);

// Project each room in the catalog, including empty and single-object examples.
// Both the labels and the hit tests operate in logical screen pixels.
const rooms = cells.filter(row => row[5]);
let placements = 0;
for (const [width, height] of [[658,1180], [315,560], [1240,585]]) {
  for (const [key] of rooms) {
    const rows = objects[key] || [], camera = {dx:0, dy:0, zoom:1};
    const view = roomView(rows, width, height, camera);
    const points = rows.map(ref => {
      const [x, y] = view.screen(ref[3], ref[4]);
      assert(x >= 31.99 && x < width - 31.99 && y >= 31.99 && y < height - 31.99, key);
      assert.deepEqual(view.position({x,y}).map(v=>Math.round(v)+0), ref.slice(3,5));
      return {x,y,ref};
    });
    const occupied = points.map(p => [p.x-6,p.y-6,p.x+6,p.y+6]);
    const labels = interiorLabels(points, rows[0]?.[0], width, height, t=>t.length*6);
    for (const {left, top, width:w} of labels) {
      assert(left >= 0 && top >= 0 && left+w <= width && top+18 <= height);
      for (const [l,t,r,b] of occupied) assert(left >= r || top >= b || left+w <= l || top+18 <= t);
      occupied.push([left, top, left+w, top+18]);
      placements++;
    }
    const anchor = {x:width * .29, y:height * .81};
    const before = view.position(anchor);
    for (let step = 0; step < 4; step++) {
      const projection = roomView(rows, width, height, camera);
      zoomAbout(camera, zoomStep, anchor, projection, width, height);
      const [x,y] = roomView(rows,width,height,camera).screen(...before);
      assert(Math.hypot(x-anchor.x, y-anchor.y)<1e-6, key);
    }
  }
}
assert(placements > 0);
const point = {x:8, y:5, point:[0,0,2]}, symbol = {x:12, y:5, m:["Location"]};
for (const pair of [[point,symbol],[symbol,point]]) {
  assert.equal(mapHit(pair,{x:8,y:5}),symbol);
  assert.equal(mapHit(pair,{x:3,y:4}),undefined);
  assert.equal(mapHit(pair,{x:3,y:5}),symbol);
  assert.equal(mapHit([point],{x:8,y:10}),point);
}
console.log("Camera checks", { interiors:rooms.length, sizes:3, placements });

console.log({ worlds: worlds.length, cells: byCell.size, sharedOrigins, covered, terrain, triangles, references, markers, sampledCells: Object.keys(objects).length });
