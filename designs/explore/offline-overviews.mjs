// SPDX-License-Identifier: 0BSD
// node offline-overviews.mjs <private public directory> <private review output directory>
// Only the review package should contain the bundled game metadata.
import { readFile, writeFile, mkdir } from "node:fs/promises";
import { join, resolve } from "node:path";
import { gunzipSync } from "node:zlib";
import { employeeData } from "./public/demo/awe-archive-dialogue.js";
import { decodedGroups } from "./public/demo/neversoft-data.js";
import { archiveSummary, fileSummary } from "./public/demo/overview.js";

if (process.argv.length !== 4) throw Error("Provide the private public and output directories.");
const media = join(resolve(process.argv[2]), "demo", "models");
const output = resolve(process.argv[3]);
const data = async file => JSON.parse(await readFile(join(media, file), "utf8"));
const source = file => readFile(new URL("./public/demo/" + file, import.meta.url), "utf8");
const [files, folders, water, cabinet, discs, panes, overview, styles] = await Promise.all([
  data("bethesda-files/catalog.json"), data("awe-folder-data/catalog.json"), data("awe-archive/water.json"),
  readFile(join(media, "awe-cabinet/index.json.gz")),
  Promise.all(["t2", "sm"].map(game => data("neversoft-data/" + game + ".json"))),
  source("panes.js"), source("overview.js"),
  Promise.all(["workspace.css", "panes.css", "data-overviews.css"].map(source)),
]);
const samples = files.map(file => ({
  id: file.id, app: "Bethesda", name: file.file, summary: fileSummary(file),
}));
for (const [i, disc] of discs.entries()) {
  const records = [], rows = [];
  for (const group of decodedGroups(disc, true)) {
    rows.push({ label: group.label, value: group.rows.length, href: "#records/" + encodeURIComponent(group.label) });
    for (const row of group.rows) records.push([row.name, group.label, row.file]);
  }
  samples.push({
    id: i ? "sm" : "t2", app: "Neversoft", name: disc.folder, records,
    summary: { facts: [{ label: "Source", value: disc.folder }], groups: [{ title: "Decoded records", rows }] },
  });
}
for (const [id, { facts, groups }] of Object.entries(folders.sources)) {
  samples.push({ id: "folder-" + id, app: "AWE", name: facts[0].value, summary: { facts, groups } });
}
for (const archive of [water, employeeData(JSON.parse(gunzipSync(cabinet)), [])]) {
  samples.push({
    id: archive.id || "water", app: "AWE", name: archive.name, summary: archiveSummary(archive),
    records: archive.entries.map(entry => [entry.originalPath, entry.kind, entry.id]),
  });
}

const inline = js => "data:text/javascript;base64," + Buffer.from(js).toString("base64");
const module = inline(overview.replace('"./panes.js"', JSON.stringify(inline(panes))));
const html = `<!doctype html>
<html lang="en">
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>Overview · Multitool design review</title>
<style>
${styles.join("\n")}
body{display:block;min-height:100dvh}
header, .list-tools {display:flex;flex-wrap:wrap;align-items:center;gap:10px;padding:10px 16px;border-bottom:1px solid var(--edge)}
header{background:#1d1d1d}
header strong{font-size:16px}
header select{min-width:0;flex:1;max-width:550px}
header label, output{color:var(--muted)}
header a{margin-left:auto;color:var(--accent);text-decoration:none}
header a[hidden]{display:none}
#stage{overflow-wrap:anywhere}
.list-tools input{flex:1;min-width:100px;max-width:340px}
table{width:100%;border-collapse:collapse;text-align:left;table-layout:fixed}
th,td{padding:7px 16px;border-bottom:1px solid var(--edge)}
th{background:var(--pane);font-weight:600}
th:first-child{width:50%}
@media(max-width:540px){header select{flex-basis:100%;max-width:100%}th,td{padding:6px 8px}}
</style>
<header>
<strong>Overview</strong><label for="source">Sample source</label><select id="source"></select>
<a id="review" href="index.html">Screen review</a>
</header>
<div id="stage"></div>
<script type="module">
import { showOverview } from "${module}";
const samples = ${JSON.stringify(samples).replaceAll("<","\\u003c")};
const picker = document.querySelector("#source"), stage = document.querySelector("#stage");
const review = document.querySelector("#review");
review.hidden = !new URLSearchParams(location.search).has("review");
for (const item of samples) picker.add(new Option(item.app + " · " + item.name, item.id));
function render() {
  const [id, encoded] = location.hash.slice(1).split("/");
  const sample = samples.find(s => s.id === id) || samples[0];
  picker.value = sample.id;
  const back = () => { location.hash = sample.id };
  function records(type) {
    location.hash = sample.id + "/" + (type == null ? "*" : encodeURIComponent(type));
  }
  if (!encoded || !sample.records) {
    showOverview(stage, sample.summary, records);
    for (const link of stage.querySelectorAll(".overview-count[href]"))
      link.href = "#" + sample.id + "/" + link.hash.split("/").pop();
    return;
  }
  const type = encoded === "*" ? null : sample.records.find(row => encodeURIComponent(row[1]) === encoded)?.[1];
  if (type === undefined) return back();
  stage.innerHTML = '<div class="list-tools"><button>Back to overview</button><input type="search" aria-label="Find records" placeholder="Find records"><output></output></div><table><thead><tr><th>Name</th><th>Type</th><th></th></tr></thead><tbody></tbody></table>';
  stage.querySelector("button").onclick = back;
  stage.querySelector("th:last-child").textContent = sample.app === "AWE" ? "Record ID" : "File";
  const input = stage.querySelector("input"), body = stage.querySelector("tbody");
  function search() {
    const q = input.value.trim().toLowerCase();
    const matches = sample.records.filter(row => (type === null || row[1] === type) &&
      row.some(cell => String(cell).toLowerCase().includes(q)));
    const fragment = document.createDocumentFragment();
    for (const row of matches) {
      const tr = document.createElement("tr");
      for (const value of row) tr.insertCell().textContent = value;
      fragment.append(tr);
    }
    body.replaceChildren(fragment);
    stage.querySelector("output").textContent = (type || "All records") + " · " + matches.length.toLocaleString("en-US") + " shown";
  }
  input.oninput = search;
  search();
}
picker.onchange = () => { location.hash = picker.value };
window.onhashchange = render;
render();
</script>
</html>`;
await mkdir(output, { recursive: true });
await writeFile(join(output, "overviews.html"), html);
console.log("Wrote", samples.length, "offline summaries", samples.map(s => s.id).join(", "));
