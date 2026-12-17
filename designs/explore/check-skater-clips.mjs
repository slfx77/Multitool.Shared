// SPDX-License-Identifier: 0BSD
// node check-skater-clips.mjs [private-site-public-directory]
import assert from "node:assert/strict";
import {readFile} from "node:fs/promises";
import {resolve} from "node:path";
import {gunzipSync} from "node:zlib";
import {readTracks, packClips, skater} from "./public/demo/neversoft-skater.js";

const root = resolve(process.argv[2] || "public", "demo/models");
const gz = async file => gunzipSync(await readFile(resolve(root,file)));
const base = await gz("neversoft-mesh-art/skater_m_Idle.glb.gz");
const data = await gz("neversoft-mesh-discovery/skater-tracks.gz");
const bank = await readTracks(base, data);
const catalog = JSON.parse(await readFile(resolve(root, "neversoft-mesh-discovery/catalog.json")));
const source = JSON.parse(await gz("neversoft-mesh-discovery/"+catalog.rows[skater].model));
const matching = source.clips.filter((c,i) => c.matches && !bank.incompatible[i]).map(c=>c.name);
assert.deepEqual([...bank.entries.keys()], matching);
assert.equal(matching.length, 647);
assert.equal(source.pickers["crowd-folder"].length, 7);
assert.ok(source.pickers["crowd-folder"].every(i=>bank.incompatible[i] === 11));
assert.equal(source.clips.filter(c=>!c.matches).length, 282);
const raw = await packClips(bank, matching);
const file = Buffer.from(raw.buffer,raw.byteOffset,raw.byteLength);
assert.equal(file.readUInt32LE(8),file.length);
const head = file.readUInt32LE(12);
const doc = JSON.parse(file.subarray(20,20+head));
assert.equal(doc.buffers[0].byteLength,file.length-head-28);
assert.deepEqual(doc.animations.map(a=>a.extras.source), matching);
assert.equal(new Set(doc.animations.map(a=>a.name)).size,matching.length);
for(const a of doc.animations) {
  assert.equal(a.channels.length,57);
  for (const channel of a.channels) {
    const sampler = a.samplers[channel.sampler];
    const {input,output} = sampler;
    assert.ok(doc.skins[0].joints.includes(channel.target.node));
    assert.equal(doc.accessors[input].count, doc.accessors[output].count);
    assert.equal(doc.accessors[output].type,channel.target.path==="rotation"?"VEC4":"VEC3");
    const {min,max} = doc.accessors[input];
    assert.ok(max[0]>=min[0] && min[0]>=0);
  }
}
await assert.rejects(packClips(bank, ["missing.ska"]), /does not fit/);
await assert.rejects(packClips(bank, matching, AbortSignal.abort()), {name:"AbortError"});
const cancel = new AbortController();
setTimeout(()=>cancel.abort(),0);
await assert.rejects(packClips(bank,matching,cancel.signal), {name:"AbortError"});
data[data.length-1] ^= 1;
await assert.rejects(readTracks(base,data), /does not match/);
console.log("Verified 647 animations, 36,879 channels, rig mismatches, cancellation and checksums.");
