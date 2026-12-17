// SPDX-License-Identifier: 0BSD
import assert from "node:assert/strict";
import {createHash} from "node:crypto";
import {gunzipSync} from "node:zlib";

// An actor is a class-art binding. Two classes can reference the same file.
export function stageAweActors(read, emit) {
  const records = "demo/models/awe-actors/", media = "demo/models/awe-actor-art/";
  const catalog = read(records + "catalog.json"), index = read(media + "index.json");
  const {sources} = JSON.parse(catalog), art = JSON.parse(index);
  const expected = new Map([["boy-genius", [175,175]], ["jimmy-negatron", [15,13]]]);
  assert.deepEqual(new Set(sources.map(s => s.id)), new Set(expected.keys()));
  assert.equal(sources.length, expected.size);
  const sent = new Map();
  function verified(path, size, hash) {
    if (sent.has(path)) {
      assert.equal(sent.get(path), hash);
      return;
    }
    const data = read(path);
    const bytes = path.endsWith(".gz") ? gunzipSync(data) : data;
    assert.equal(bytes.length, size, path);
    assert.equal(createHash("sha256").update(bytes).digest("hex"), hash, path);
    if (path.endsWith(".png")) {
      assert.equal(bytes.toString("hex",0,8), "89504e470d0a1a0a");
      assert.equal(bytes.readUInt32BE(16), art.thumbnailSize);
      assert.equal(bytes.readUInt32BE(20), art.thumbnailSize);
    }
    if (path.endsWith(".glb.gz")) {
      assert.equal(bytes.toString("ascii",0,4), "glTF");
      assert.equal(bytes.readUInt32LE(8), size);
    }
    emit(path, data);
    sent.set(path,hash);
  }
  for (const source of sources) {
    const entries = art.sources[source.id], seen = new Set();
    for (const row of source.actors) {
      const key = row.artPath.replaceAll("\\","/").toLowerCase();
      const entry = entries[key];
      assert(entry, key);
      assert.match(row.sha256, /^[0-9a-f]{64}$/);
      assert.equal(row.bytes, "originals/"+row.sha256+".gz");
      assert.equal(row.sha256, entry.sourceSha256, key);
      for (const file of [entry.model, entry.thumbnail]) {
        assert(file.startsWith(source.id+"/") && !file.includes(".."));
        assert.match(file, /^[\w-]+\/[\w.-]+$/);
      }
      assert(entry.model.endsWith(".glb.gz") && entry.thumbnail.endsWith(".png"));
      verified(records + row.bytes, row.size, row.sha256);
      verified(media + entry.thumbnail, entry.thumbnailBytes, entry.thumbnailSha256);
      verified(media + entry.model, entry.modelBytes, entry.modelSha256);
      seen.add(key);
    }
    assert.deepEqual(seen, new Set(Object.keys(entries)));
    assert.deepEqual([source.actors.length, seen.size], expected.get(source.id));
  }
  assert.equal(sent.size, 188*3);
  emit(records + "catalog.json", catalog);
  emit(media + "index.json", index);
}
