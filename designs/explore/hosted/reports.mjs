// SPDX-License-Identifier: 0BSD
import assert from "node:assert/strict";
import {createHash} from "node:crypto";
import {gunzipSync} from "node:zlib";

// Catalog paths also serve as the Gallery's report keys. Keep the exact gzip
// members so the browser can assemble a ZIP without buffering the full text.
export function stageReports(read, emit) {
  const root = "demo/models/reports/";
  const catalog = read(root + "catalog.json");
  const scopes = JSON.parse(catalog);
  const expected = {plugin:50, dump:4, master:89, "oregon-file":2,
    "oregon-folder":2, "oregon-exe":2, mixed:3};
  assert.deepEqual(Object.fromEntries(Object.entries(scopes).map(([key, rows])=>[key, rows.length])), expected);
  const seen = new Set();
  for (const [scope, rows] of Object.entries(scopes)) {
    const names = new Set();
    for (const report of rows) {
      const {path, name, sha256, size} = report;
      assert(path.startsWith(scope + "/") && /^[a-z-]+\/\d+\.gz$/.test(path),path);
      assert(!seen.has(path) && !names.has(name.toLowerCase()), name);
      assert(!/[\\/\0]/.test(name) && /\.(csv|txt|json)$/i.test(name), name);
      const payload = read(root+path);
      assert.equal(payload.readUInt32BE(0), 0x1f8b0800, path);
      assert.equal(payload.readUInt32LE(payload.length-4), size, path);
      const bytes = gunzipSync(payload);
      assert.equal(bytes.length, size, path);
      assert.equal(createHash("sha256").update(bytes).digest("hex"), sha256, path);
      emit(root+path, payload);
      seen.add(path);
      names.add(name.toLowerCase());
    }
  }
  emit(root+"catalog.json",catalog);
}
