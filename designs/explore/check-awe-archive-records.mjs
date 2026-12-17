// SPDX-License-Identifier: 0BSD
// node check-awe-archive-records.mjs <private-public>
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import { resolve } from "node:path";
import { gunzipSync } from "node:zlib";
import { employeeData } from "./public/demo/awe-archive-dialogue.js";
import { recordOutputs } from "./public/demo/awe-archive-data.js";

const root = resolve(process.argv[2], "demo/models");
const cab = JSON.parse(gunzipSync(await readFile(resolve(root, "awe-cabinet/index.json.gz"))));
const archive = employeeData(cab, []);
const whole = new Set(), expanded = new Set();
let containers = 0, parts = 0;
for (const entry of archive.entries) {
  const member = cab.members[entry.index];
  assert(entry.readable && !entry.renamed);
  const original = [{ name: member.path, start: 0, end: member.size }];
  assert.deepEqual(recordOutputs(archive, entry, false, whole), original);
  const outputs = recordOutputs(archive, entry, true, expanded);
  if (!member.children?.length) {
    assert.deepEqual(outputs, original);
    continue;
  }
  containers++;
  assert.equal(outputs.length, member.children.length);
  parts += outputs.length;
  for (const [i, part] of outputs.entries()) {
    assert(part.name.startsWith(member.path + "/"));
    const [, , , start, size] = member.children[i];
    assert.deepEqual([part.start, part.end], [start, start + size]);
  }
}
assert.deepEqual([whole.size, containers, parts, expanded.size], [1440, 315, 5521, 6646]);

// Probe excluded sizes and conflicts without pretending they occur on the reviewed disc.
const limit = 256 * 1024 * 1024;
const cases = [
  [{ size: limit, stored: limit }, true],
  [{ size: limit + 1 }, false],
  [{ stored: limit + 1 }, false],
  [{ stored: limit + 1, compressed: false }, true],
  [{ stored: -1 }, false],
  [{ offset: -1 }, false],
  [{ size: -1 }, false],
];
const sample = cab.members[cab.sample];
for (const [i, [change]] of cases.entries()) cab.members[i] = { ...sample, ...change };
assert.deepEqual(employeeData(cab, []).entries.slice(0, cases.length).map(e => e.readable),
  cases.map(([, expected]) => expected));
const entry = archive.entries[cab.sample];
sample.children = [["Canv", 0, "same", 0, 2], ["Canv", 1, "SAME", 2, 4]];
const names = recordOutputs(archive, entry, true, new Set()).map(o => o.name);
assert.deepEqual(names, [sample.path + "/Canv/same", sample.path + "/Canv/SAME~1026-1"]);
for (const [start, size] of [[-1, 1], [1, -1], [entry.size, 1], [0.5, 1]]) {
  sample.children = [["Canv", 0, "", start, size]];
  assert.throws(() => recordOutputs(archive, entry, true, new Set()), /outside/);
}
console.log("Verified", whole.size, "archive members,", containers, "OMTs,", parts, "parts and", expanded.size, "expanded paths.");
