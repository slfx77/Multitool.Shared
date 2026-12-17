// SPDX-License-Identifier: 0BSD
// node check-terminal-records.mjs <private-public-directory>
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import { resolve } from "node:path";
import { terminalCatalog, terminalInspector } from "./public/demo/fallout-terminals.js";
import Records from "./public/demo/models/records.js";

const root = process.argv[2] || process.env.MULTITOOL_DESIGN_PUBLIC || "public";
const file = resolve(root, "demo/models/fallout-terminals.json");
globalThis.fetch = async url => {
  assert.equal(url, "./models/fallout-terminals.json");
  return { ok: true, json: async () => JSON.parse(await readFile(file, "utf8")) };
};

// Only the inspector's generated fields and links matter in this check. It never opens a browser.
class Element {
  children = [];
  constructor(tag) { this.tag = tag; }
  append(...nodes) { this.children.push(...nodes); }
  get childElementCount() { return this.children.filter(n => n instanceof Element).length; }
  get textContent() { return this.children.map(n => n instanceof Element ? n.textContent : n).join(""); }
  *elements() {
    yield this;
    for (const n of this.children) if (n instanceof Element) yield* n.elements();
  }
}
globalThis.document = { createElement: tag => new Element(tag) };

const { nv, fo3 } = await terminalCatalog();
for (const [source, count, choices, notes] of [[nv, 344, 895, 399], [fo3, 378, 1339, 516]]) {
  assert.equal(source.index.size, count);
  assert.equal(source.terminals.length, count);
  assert.equal(source.terminals.reduce((n, t) => n + t.items.length, 0), choices);
  assert.equal(source.references.size, notes);
  assert.equal(Object.keys(source.notes).length, notes);
  for (const doc of source.terminals) {
    assert.match(doc.id, /^[0-9A-F]{8}$/);
    assert(Number.isInteger(doc.flags) && doc.flags >= 0 && doc.flags <= 255);
    assert(Number.isInteger(doc.server));
    for (const [index, entry] of doc.items.entries()) {
      assert(Number.isInteger(entry.action) && entry.action >= 0 && entry.action <= 255);
      assert(Number.isInteger(entry.conditions) && entry.conditions >= 0);
      if (entry.terminal) assert(source.index.has(entry.terminal), doc.id);
      if (entry.note) {
        assert.equal(source.notes[entry.note].id, entry.note);
        assert(source.references.get(entry.note).some(([record, n]) => record === doc && n === index + 1));
      }
    }
  }
}

const records = new Records();
records.state.kind.nv = "T";
assert.deepEqual(records.renderVals().rows.map(r => r.rowId), nv.terminals.map(doc => doc.id));
assert.equal(terminalInspector("FFFFFFFF", false, false), undefined);

let inspections = 0;
for (const doc of nv.terminals) {
  for (const simple of [false, true]) for (const linksOnly of [false, true]) {
    const panel = terminalInspector(doc.id, simple, linksOnly);
    const expected = [];
    const layout = "#layouts/nv/" + doc.id;
    if (linksOnly) expected.push(layout);
    for (const [index, entry] of doc.items.entries()) {
      const ordinal = index + 1;
      if (entry.terminal) expected.push("#records/nv/T/" + entry.terminal + (simple ? "?view=simple" : ""));
      if (entry.note) expected.push(["#records/nv/N", entry.note, doc.id, ordinal, 1].join("/"));
      if (!linksOnly || entry.terminal || entry.note) expected.push(layout + "/" + ordinal);
    }
    const nodes = [...panel.elements()];
    assert.deepEqual(nodes.filter(n => n.tag === "a").map(n => n.href), expected, doc.id);
    const groups = nodes.filter(n => n.className === "record-group");
    if (!linksOnly) {
      assert.equal(groups.length, doc.items.length);
      for (const [index, group] of groups.entries()) {
        const item = doc.items[index];
        assert.equal(group.open, doc.items.length <= 2);
        assert.equal(group.children[0].textContent, (index + 1) + ". " + (item.text || "Untitled entry"));
        assert.equal(group.children[1].children[1].textContent, item.result || "—");
        assert.equal(group.children[3].children[1].textContent, item.conditions ? item.conditions + " · Not evaluated" : "None");
      }
    }
    assert.equal(nodes.filter(n => n.className === "term-place").length, doc.placements.length);
    inspections++;
  }
}

// The two records have identical display names. Verify the same destinations as capture-native.ps1.
const parent = nv.index.get("00166B52"), child = nv.index.get("00166B53");
assert.equal(parent.name, child.name);
assert.equal(parent.items[0].terminal, child.id);
assert.deepEqual(child.items.map(entry => entry.action), [2, 0]);
const atrium = nv.index.get("000E88AC");
assert.equal(atrium.items[0].note, "000E88A0");
assert(atrium.placements.some(p => p.id === "000E8892" && p.cell === "000E6A6E"));
console.log(inspections, "New Vegas inspections, 722 terminal records, 2,234 menu entries and 915 linked notes passed.");
