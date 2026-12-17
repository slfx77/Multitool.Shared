// SPDX-License-Identifier: 0BSD
// node check-awe-audio.mjs [path to the private review's public directory]
import assert from "node:assert/strict";
import { createHash } from "node:crypto";
import { readFile } from "node:fs/promises";
import { resolve } from "node:path";
import { gunzipSync } from "node:zlib";
import { exportMedia, loadMedia, waveform, wavePreview } from "./public/demo/awe-media-data.js";

const base = resolve(process.argv[2] || "public", "demo/models");
const load = path => readFile(resolve(base, path));
const json = async path => JSON.parse(await load(path));
const sha = bytes => createHash("sha256").update(bytes).digest("hex");
const indexed = (await json("awe-media/catalog.json")).filter(row => row.kind === "sounds");
const model = await json("awe-recovery/index.json");
const pack = gunzipSync(await load("awe-recovery/assets.gz"));
assert.equal(pack.length, model.length);
assert.equal(sha(pack), model.sha256);

let loops = 0;
async function checkWave(row, bytes) {
  assert.equal(bytes.toString("ascii", 0, 4), "RIFF");
  assert.equal(bytes.toString("ascii", 8, 12), "WAVE");
  assert.equal(bytes.readUInt32LE(4) + 8, bytes.length);
  const chunks = new Map();
  for (let at = 12; at + 8 <= bytes.length;) {
    const size = bytes.readUInt32LE(at + 4);
    assert.ok(at + 8 + size <= bytes.length);
    chunks.set(bytes.toString("ascii", at, at + 4), { start: at + 8, size });
    at += 8 + size + (size % 2);
  }
  const fmt = chunks.get("fmt ").start;
  assert.equal(bytes.readUInt16LE(fmt), 1);
  assert.equal(bytes.readUInt16LE(fmt + 2), row.channels);
  assert.equal(bytes.readUInt32LE(fmt + 4), row.rate);
  assert.equal(bytes.readUInt16LE(fmt + 14), row.bits);
  const stride = row.channels * row.bits / 8;
  assert.deepEqual(chunks.get("data"), { start: row.samples, size: row.frames * stride });
  const original = Buffer.from(await wavePreview(row, bytes, false).arrayBuffer());
  assert.ok(original.equals(bytes));
  let columns = 0, peak = 0;
  const brush = {
    fillRect(x,y,w,h) {
      assert.equal(x, columns++);
      assert.ok(y >= 0 && y <= 50 && w === 1 && h >= 1 && h <= 100);
      peak = Math.max(peak, h);
    }
  };
  waveform(row, bytes, { width: 192, height: 100, getContext: () => brush });
  assert.equal(columns, 192);
  const pcm = bytes.subarray(row.samples, row.samples + row.frames * stride);
  const silent = pcm.every(value => value === (row.bits === 8 ? 128 : 0));
  if (row.file) assert.equal(silent, row.file === "voicegamelogos-0.wav");
  if (silent) assert.equal(peak, 1);
  else if (!row.duplicate && !row.silent) assert.ok(peak > 1);
  if (!row.loops.length) return;
  const sampler = chunks.get("smpl").start;
  const start = bytes.readUInt32LE(sampler + 44), end = bytes.readUInt32LE(sampler + 48);
  assert.deepEqual(row.loops[0], [start, end]);
  const intro = bytes.subarray(row.samples, row.samples + (end + 1) * stride);
  const phrase = intro.subarray(start * stride);
  const passes = Math.min(64, Math.ceil(300 * row.rate / (end + 1 - start)));
  const loop = Buffer.from(await wavePreview(row, bytes, true).arrayBuffer());
  assert.equal(loop.length, 44 + intro.length + passes * phrase.length);
  assert.equal(loop.readUInt32LE(40), loop.length - 44);
  assert.ok(loop.subarray(44, 44 + intro.length).equals(intro));
  for (let pos = 44 + intro.length; pos < loop.length; pos += phrase.length)
    assert.ok(loop.subarray(pos, pos + phrase.length).equals(phrase));
  assert.ok(original.equals(bytes));
  loops++;
}

for (const row of indexed) {
  const bytes = await load("awe-media/" + row.file);
  assert.equal(bytes.length, row.size);
  assert.equal(sha(bytes), row.sha);
  await checkWave(row, bytes);
}
let total = 0;
const recovered = new Set();
for (const source of model.sources) {
  for (const row of source.rows.filter(r => r.kind === "Wave")) {
    const bytes = pack.subarray(row.start, row.start + row.length);
    assert.equal(bytes.length, row.length);
    await checkWave(row, bytes);
    total++;
    if (!row.silent && !row.duplicate) recovered.add(source.path + "/" + row.offset);
  }
}
assert.deepEqual([indexed.length, total, recovered.size], [5, 138, 6]);
assert.ok(loops >= 1);
// Verify that the recovery browser projects the same six entries and hands
// original bytes to export, even when the player can render a longer loop.
const oldFetch = globalThis.fetch;
try {
  globalThis.fetch = async url => {
    const part = String(url).split("/models/").pop();
    assert.ok(/^awe-(media|recovery)\/[a-z0-9.-]+$/i.test(part), part);
    return new Response(await load(part));
  };
  const sounds = await loadMedia("sounds");
  const hidden = await loadMedia("sounds", "recovery");
  assert.deepEqual(new Set(hidden.map(r => r.file)), recovered);
  assert.equal(new Set(hidden.map(r => r.source)).size, 4);
  assert.equal(sounds.length, indexed.length);
  for (const row of [...sounds, ...hidden]) {
    const parts = await exportMedia(row, "original");
    assert.equal(parts.length, 1);
    const [[name, blob]] = parts;
    assert.equal(name, row.source + "/" + row.name + ".wav");
    const original = row.recovered ? pack.subarray(row.start, row.start + row.length) : await load("awe-media/" + row.file);
    assert.ok(original.equals(Buffer.from(await blob.arrayBuffer())));
  }
} finally {
  globalThis.fetch = oldFetch;
}
console.log({ indexed: indexed.length, carved: total, recovered: recovered.size, loops });
