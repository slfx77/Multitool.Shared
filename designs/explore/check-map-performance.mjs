// SPDX-License-Identifier: 0BSD
// No game data or browser required. See Bethesda's Core/WorldData/Detail and PerformanceSettingsCard.
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import { initPerformance, resolvePerformance, usePreset } from "./public/demo/bethesda-performance.js";

const data = JSON.parse(await readFile(new URL("./public/demo/models/new-vegas-performance.json", import.meta.url)));
const defaults = {};
initPerformance(defaults, data);
assert.deepEqual([defaults.preset, defaults.placedLights, defaults.lightDistance, defaults.lightLimit],
  ["Faithful", true, 16, 0]);
assert.deepEqual([data.lights.maxDistance, data.lights.maxLimit, data.lights.step], [256, 65536, 16]);

// ViewerDetailPresetTable.Current and GroundDetail.Choices.
const expected = {
  Faithful: ["Game best", "Game", true, "As the game"],
  Performance: ["Game low", "Game", true, "As the game"],
  Quality: ["Game best", "Never", false, "64 cells"],
};
const controls = s => [s.drawMode, s.lodMode, s.merged, s.ground];
assert.deepEqual(data.presets.map(p => p.name), Object.keys(expected));
assert.deepEqual(data.groundModes, ["As the game", "8 cells", "16 cells", "32 cells", "64 cells"]);
let cases = 0;
for (const preset of data.presets) {
  const base = expected[preset.name];
  for (const draw of ["Game best", "Game low", 1, 16, 31, 48, 195])
  for (const lod of ["Game", "Never", 1, 16, 31, 195])
  for (const merged of [true, false])
  for (const ground of data.groundModes) {
    const s = { ...defaults, placedLights: false, lightDistance: 256, lightLimit: 512 };
    usePreset(s, preset);
    assert.deepEqual(controls(s), base);
    s.merged = merged;
    s.ground = ground;
    s.drawMode = Number.isFinite(draw) ? "Custom" : draw;
    s.drawDistance = draw;
    s.lodMode = Number.isFinite(lod) ? "Custom" : lod;
    s.lod = lod;
    const { changed, max } = resolvePerformance(s, data);
    // DetailDistances.For uses the smaller active radius. Never removes the LOD cutoff.
    const a = Number.isFinite(draw) ? draw : 125000 / 4096;
    const b = lod === "Never" ? null : lod === "Game" ? 16 : lod;
    assert.equal(max, Math.floor(800000 / 4096));
    assert.equal(changed, [draw, lod, merged, ground].filter((v, i) => v !== base[i]).length);
    assert.deepEqual([s.drawDistance, s.lod, s.fullDetailCells], [a, b, Math.min(a, b ?? a)]);
    usePreset(s, preset);
    assert.equal(resolvePerformance(s, data).changed, 0);
    assert.deepEqual([s.placedLights, s.lightDistance, s.lightLimit], [false, 256, 512]);
    cases++;
  }
}
const custom = { ...defaults, drawMode: "Custom", lodMode: "Custom", lod: null };
resolvePerformance(custom, data);
assert.deepEqual([custom.drawDistance, custom.lod], [31, 16]);
custom.drawDistance = 200;
custom.lod = 0;
resolvePerformance(custom, data);
assert.deepEqual([custom.drawDistance, custom.lod], [195, 1]);
console.log("Verified", cases, "New Vegas map configurations, independent lighting and custom distance limits.");
