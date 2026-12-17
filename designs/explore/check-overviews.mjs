// SPDX-License-Identifier: 0BSD
// node check-overviews.mjs <private public directory>
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import { join } from "node:path";
import { gunzipSync } from "node:zlib";
import { employeeData } from "./public/demo/awe-archive-dialogue.js";
import { archiveSummary, countGroups, fileSummary, summaryText } from "./public/demo/overview.js";

const base = join(process.argv[2] || process.env.MULTITOOL_DESIGN_PUBLIC || "public", "demo", "models");
const json = async file => JSON.parse(await readFile(join(base, file), "utf8"));
const [files, folders, water, cabinet] = await Promise.all([
  json("bethesda-files/catalog.json"), json("awe-folder-data/catalog.json"), json("awe-archive/water.json"),
  readFile(join(base, "awe-cabinet/index.json.gz")),
]);

const plugin = fileSummary(files.find(file => file.id === "plugin"));
const all = summaryText(plugin);
assert.match(all, /GunRunnersArsenal\.esm/);
assert.match(all, /778.*666/);
assert.match(all, /Other Records\nAMEF\t19\nADDN\t1/);
assert.equal(countGroups(plugin.groups, " aMeF ")[0].rows.length, 1);
assert.equal(countGroups(plugin.groups, "other records")[0].rows.length, 2);
assert.equal(countGroups(plugin.groups, "no such group").length, 0);
assert.equal(summaryText(plugin), all);
assert.match(summaryText(fileSummary(files.find(file => file.id === "dump"))), /Reconstructed: 0/);

const folder = folders.sources.jimmy;
assert.match(summaryText(folder), /DATA1\/gam/);
for (const query of ["3,299", "3299", "objects"]) {
  assert.deepEqual(countGroups(folder.groups, query).map(g => g.rows.map(r => r.label)), [["Objects"]]);
}
const model = archiveSummary(water);
assert.deepEqual(countGroups(model.groups).map(g => g.title), ["Records by type"]);
assert.deepEqual(Object.fromEntries(model.types.map(row => [row.label, row.value])), { Image: 1, Model: 1, Other: 12 });
assert.equal(countGroups(model.groups, "tables").length, 0);
assert.doesNotMatch(summaryText(model), /Script tables/);

const employee = archiveSummary(employeeData(JSON.parse(gunzipSync(cabinet)), []));
assert.equal(employee.types.reduce((sum, row) => sum + row.value, 0), 1440);
assert.equal(employee.types.find(row => row.label === "OMT").value, 315);
assert.match(summaryText(employee), /Dialogue tables\t50/);
assert.equal(countGroups(employee.groups, "1,440").length, 0); // Source totals are facts.
const links = [{ title: "Decoded records", spanning: true, rows: [
  { label: "Levels", value: 10, href: "#records/t2/Levels" }, { label: "Empty", value: 0 },
] }];
assert.equal(countGroups(links, "levels")[0].rows[0].href, "#records/t2/Levels");
assert.equal(countGroups(links)[0].spanning, true);
assert.equal(countGroups(links)[0].rows.length, 1);
console.log("Overview checks passed for search, totals, zero counts, record scopes, links and copied summaries.");
