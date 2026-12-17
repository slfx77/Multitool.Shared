// SPDX-License-Identifier: 0BSD
import assert from "node:assert/strict";
import {createHash} from "node:crypto";
import {gunzipSync,gzipSync} from "node:zlib";

// Contents and Export open the original bytes and prepared outputs separately
// from the parsed model. A folder and its GAM subfolder can share these files.
export function stageAweScripts(read,emit) {
  const base = "demo/models/awe-scripts/";
  const sent = new Map(), ids = new Set(), sources = [];
  function include(path, entry) {
    assert.match(path,/^[\w-]+\/(?:original|json|text|table\.tsv|all\.tsv|dialogue\.tsv)\.gz$/);
    if (sent.has(path)) {
      assert.equal(sent.get(path), entry.sha256);
      return;
    }
    // One decoded table is empty. Its writer left a zero-byte file without a gzip header.
    const original = read(base+path);
    const stored = !original.length && entry.size === 0 ? gzipSync(original) : original;
    const data = gunzipSync(stored);
    assert.equal(data.length, entry.size, path);
    assert.equal(createHash("sha256").update(data).digest("hex"), entry.sha256, path);
    emit(base+path,stored);
    sent.set(path,entry.sha256);
  }
  for (const name of ["catalog.json","catalog.additions.json"]) {
    const catalog = JSON.parse(read(base+name));
    sources.push(...catalog.sources);
    for (const file of catalog.files) {
      assert(!ids.has(file.id));
      ids.add(file.id);
      include(file.bytes,file);
      for (const out of Object.values(file.outputs)) if (out) include(out.path,out);
    }
  }
  for (const source of sources) {
    assert(source.files.every(id=>ids.has(id)));
    assert(source.files.includes(source.defaultFile));
    for (const out of [source.tsvAll,source.tsvDialogue]) if (out) include(out.path,out);
  }
  assert.deepEqual([sources.length,ids.size,sent.size],[8,404,1266]);
}
