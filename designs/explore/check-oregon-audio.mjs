// SPDX-License-Identifier: 0BSD
// node check-oregon-audio.mjs [path to the private review's public directory]
import assert from "node:assert/strict";
import { createHash } from "node:crypto";
import { readFile } from "node:fs/promises";
import { resolve } from "node:path";
import { gunzipSync } from "node:zlib";
import { readBank } from "./public/demo/oregon-banks.js";
import { renderSong } from "./public/demo/oregon-midi.js";

const root = resolve(process.argv[2] || "public", "demo/models/oregon-assets");
const load = name => readFile(resolve(root, name));
const sha = bytes => createHash("sha256").update(bytes).digest("hex");

function pcm(bytes, channels, rate, bits) {
  assert.equal(bytes.toString("ascii", 0, 4), "RIFF");
  assert.equal(bytes.readUInt32LE(4) + 8, bytes.length);
  assert.equal(bytes.toString("ascii", 8, 16), "WAVEfmt ");
  assert.equal(bytes.readUInt32LE(16), 16);
  assert.equal(bytes.readUInt16LE(20), 1);
  assert.equal(bytes.readUInt16LE(22), channels);
  assert.equal(bytes.readUInt32LE(24), rate);
  assert.equal(bytes.readUInt16LE(34), bits);
  assert.equal(bytes.toString("ascii", 36, 40), "data");
  const size = bytes.readUInt32LE(40);
  assert.equal(44 + size + size % 2, bytes.length);
  assert.equal(size % (channels * bits / 8), 0);
  return bytes.subarray(44, 44 + size);
}

const tracks = JSON.parse(await load("tracks.json"));
assert.equal(tracks.length, 179);
for (const track of tracks) {
  const raw = await load("loose/" + track.name + ".wav");
  assert.equal(sha(raw), track.sha256);
  assert.equal(raw.length, track.size);
  const data = pcm(raw, track.channels, track.rate, 8);
  assert.equal(data.length, track.frames * track.channels);
  const at = i => Math.floor(i * track.frames / 128) * track.channels;
  assert.equal(track.peaks.length, 128);
  for (let i = 0; i < 128; i++) {
    let peak = 0;
    for (let p = at(i), end = at(i + 1); p < end; p++) peak = Math.max(peak, Math.abs(data[p] - 128));
    assert.equal(peak, track.peaks[i]);
  }
}
let embedded = 0;
for (const prefix of ["", "exe-"]) {
  const records = JSON.parse(gunzipSync(await load(prefix + "index.json.gz")));
  const pack = gunzipSync(await load(prefix + "resources.gz"));
  for (const row of records.filter(r => r.kind === "EmbeddedWav")) {
    const clip = pack.subarray(row.start, row.start + row.size);
    assert.equal(clip.length, row.size);
    const rate = clip.readUInt32LE(24);
    assert.ok([8000, 11025, 22050].includes(rate));
    assert.ok(pcm(clip, 1, rate, 8).length > 0);
    embedded++;
  }
}
assert.equal(embedded, 18);
const songs = JSON.parse(await load("midi.json"));
assert.equal(songs.length, 3);
let rendered = 0;
for (const name of ["Frontier.sf2", "Dusk.sf2", "Riverside.dls"]) {
  const file = await load(name);
  const bank = readBank(name, file.buffer.slice(file.byteOffset, file.byteOffset + file.length));
  for (const song of songs) {
    const original = Buffer.from(song.original, "base64");
    assert.equal(sha(original), song.sha256);
    assert.equal(original.toString("ascii", 0, 4), "MThd");
    const wave = await renderSong(song, bank, new AbortController().signal);
    const stereo = pcm(Buffer.from(await wave.arrayBuffer()), 2, 44100, 16);
    assert.equal(stereo.length, song.frames * 4);
    assert.ok(stereo.some(value => value !== 0));
    assert.equal(sha(Buffer.from(song.original, "base64")), song.sha256);
    rendered++;
  }
}
console.log({ recordings: tracks.length, embedded, songs: songs.length, rendered });
