// SPDX-License-Identifier: 0BSD
// Usage: node load-order-headers.mjs Data catalog.json output.json
// Only export physical header evidence for records shared by these exact plugins.
// Keep the original examples for older review clients. Never copy a record body.
import assert from "node:assert/strict";
import { createHash } from "node:crypto";
import { readFileSync, writeFileSync } from "node:fs";
import { join } from "node:path";
import { inflateSync } from "node:zlib";

const [folder, input, output] = process.argv.slice(2);
const catalog = JSON.parse(readFileSync(input));
const base = "FalloutNV.esm";
assert.equal(catalog.plugins[0].file,base);
assert.equal(catalog.plugins.length,10);
const versions = new Map();
catalog.mapping = [];
const hex = n => n.toString(16).toUpperCase().padStart(6,"0");

function editor(bytes, at) {
  const length = bytes.readUInt32LE(at + 4);
  let data = bytes.subarray(at + 24, at + 24 + length);
  if (bytes.readUInt32LE(at + 8) & 0x40000) {
    const size = data.readUInt32LE(0);
    data = inflateSync(data.subarray(4),{maxOutputLength:16 * 1024 * 1024});
    assert.equal(data.length,size);
  }
  let extra = 0;
  for (let p = 0; p < data.length;) {
    const type = data.toString("ascii",p,p + 4);
    const size = extra || data.readUInt16LE(p + 4);
    p += 6;
    assert(p + size <= data.length);
    extra = type === "XXXX" ? data.readUInt32LE(p) : 0;
    if (type === "EDID") return new TextDecoder("windows-1252").decode(data.subarray(p,p + size)).split("\0")[0];
    p += size;
  }
  return "";
}

// Read the DLCs first. Only the matching master records need inspection.
for (const plugin of catalog.plugins.slice().reverse()) {
  assert.match(plugin.file,/^[a-z]+\.esm$/i);
  const bytes = readFileSync(join(folder,plugin.file));
  assert.equal(createHash("sha256").update(bytes).digest("hex"),plugin.sha256,plugin.file);
  const master = plugin.file === base;
  assert.deepEqual(plugin.masters,master ? [] : [base]);
  const u32 = p => bytes.readUInt32LE(p);
  const onam = new Set(), masters = [];
  for (let p = 24; p < 24 + u32(4);) {
    const tag = bytes.toString("ascii",p,p+4), size = bytes.readUInt16LE(p+4);
    p += 6;
    if (tag === "MAST") masters.push(bytes.toString("ascii",p,p+size-1));
    if (tag === "ONAM") {
      assert.equal(size % 4,0);
      for (let k = p; k < p+size; k += 4) onam.add(u32(k));
    }
    p += size;
  }
  assert.deepEqual(masters,plugin.masters);
  let count = 0;
  function scan(start, end) {
    for (let p = start; p < end;) {
      assert(p + 24 <= end);
      const type = bytes.toString("ascii",p,p + 4);
      const size = u32(p + 4);
      if (type === "GRUP") {
        assert(size >= 24 && p + size <= end);
        scan(p + 24,p + size);
        p += size;
        continue;
      }
      assert(p + size + 24 <= end);
      count++;
      const id = u32(p + 12);
      // Same stored ID in two distinct files, both defining their own object.
      if (id === 0x0100E79F && ["OldWorldBlues.esm","DeadMoney.esm"].includes(plugin.file)) {
        assert.equal(type,"STAT");
        catalog.mapping.push({file:plugin.file,stored:"0100E79F",editor:editor(bytes,p),offset:p});
      }
      if (id && id < 0x1000000 && (!master || versions.has(id))) {
        if (!versions.has(id)) versions.set(id, new Map());
        const set = versions.get(id);
        assert(!set.has(plugin.file),"Repeated physical record " + hex(id));
        set.set(plugin.file,{type, onam:onam.has(id), offset:p, flags:u32(p + 8), editor:editor(bytes,p)});
      }
      p += 24 + size;
    }
  }
  scan(24 + u32(4),bytes.length);
  assert.equal(count,plugin.records);
}

assert.equal(catalog.mapping.length,2);
let physical = 0, ids = 0, deleted = 0;
for (const group of catalog.overlaps) group.records = [];
for (const [id,set] of [...versions].sort(([a],[b])=>a-b)) {
  if (set.size < 2) continue;
  const group = catalog.overlaps.find(g=>g.owner === base && g.files.length === set.size &&
    g.files.every(file=>set.has(file) && !!(set.get(file).flags & 32) === g.deleted.includes(file)));
  assert(group,hex(id));
  const rows = group.files.map(f=>set.get(f));
  assert(rows.every(v=>v.type === rows[0].type));
  group.records.push({local:hex(id),type:rows[0].type,versions:rows.map(({type,...r})=>r)});
  physical += rows.length;
  ids++;
  if (group.deleted.length) deleted++;
}
for (const group of catalog.overlaps) {
  assert.equal(group.records.length,group.count);
  assert.deepEqual(group.records.slice(0,group.examples.length).map(({local,type})=>({local,type})),group.examples);
}
writeFileSync(output,JSON.stringify(catalog)+"\n");
console.log("Verified ten plugin hashes and original overlap groups.",{ids,physical,deleted});
