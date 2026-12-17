// SPDX-License-Identifier: 0BSD
// node check-repack.mjs [private-site-public-directory]
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import { resolve } from "node:path";
import { gunzipSync } from "node:zlib";
import { audioInputs, memberBytes, sampleOutput } from "./public/demo/bethesda-repack-output.js";

const root = resolve(process.argv[2] || "public", "demo/models");
async function load(directory) {
  const path = resolve(root, directory);
  const index = JSON.parse(await readFile(resolve(path, "index.json")));
  return {...index, bytes: gunzipSync(await readFile(resolve(path, "assets.gz")))};
}

const xbox = await load("bethesda-repack");
const pc = await load("bethesda-archives");
const misc = pc.sources.find(s => s.key === "misc");
const signal = new AbortController().signal;
let checks = 0;
for (const [i, build] of xbox.sources.entries()) {
  const archives = build.archives.map(file => file.name);
  assert.deepEqual(audioInputs(build, [], ["song"]), {tracks:1, embedded:0});
  assert.equal(audioInputs(build, archives, []).embedded, [59159,73242][i]);
  for (let bits = 0; bits < 16; bits++) {
    const [menus, ini, profile, donor] = [1,2,4,8].map(flag => Boolean(bits & flag));
    const {files, plan} = sampleOutput(xbox, build, misc, {menus, ini, profile, donor});
    assert.equal(plan.missing.length, donor ? 0 : 9);
    assert.deepEqual([plan.xbox,plan.fallback,plan.replaced,plan.added], donor ? [35,0,6,84] : [35,6,0,0]);
    assert.equal(files.length, (menus ? donor ? 125 : 41 : 0) + (ini ? profile ? 3 : 1 : 0));
    assert.equal(new Set(files.map(f => f.path.toLowerCase())).size, files.length);
    assert.equal(files.some(f => f.path.startsWith("Profile sample/")), ini && profile);
    if (ini) {
      const settings = files.find(f => f.path === "Fallout_default.ini");
      assert.deepEqual(settings.changes.map(c => c.key).sort(), ["SArchiveList","bUseMyGamesDirectory","sIntroMovie"]);
      const text = new TextDecoder().decode(settings.content);
      for (const name of archives) assert.ok(text.includes(name));
      assert.match(text, /bUseMyGamesDirectory=1\r\n/);
      assert.match(text, /sIntroMovie=FNV_FE_Intro\.bik\r\n/);
      if (profile) {
        const backup = files.find(f => f.kind === "Backup");
        assert.equal(new TextDecoder().decode(backup.content), xbox.profile);
      }
    }
    if (menus && !ini && !profile) {
      for (const file of files) {
        assert.ok(!file.path.toLowerCase().endsWith("falloutdict.txt"));
        assert.equal((await memberBytes(file, xbox, pc, signal)).length, file.item.length);
      }
      const first = files[0];
      await assert.rejects(memberBytes(first, xbox, pc, AbortSignal.abort()), {name:"AbortError"});
      const corrupt = {...first, item:{...first.item, sha256:"0".repeat(64)}};
      await assert.rejects(memberBytes(corrupt, xbox, pc, signal), /Checksum failed/);
    }
    checks++;
  }
}
assert.equal(checks, 32);
console.log("Verified 32 menu, donor, INI and profile combinations, audio inputs, checksums and cancellation.");
