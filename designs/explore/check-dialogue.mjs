// SPDX-License-Identifier: 0BSD
// Run with --sync to refresh only the native gallery's Goodsprings topics from the local board.
import assert from "node:assert/strict";
import { readFileSync, writeFileSync } from "node:fs";
import Conversation from "./public/demo/models/dialogue.js";
import { responseGroups, visibleLines, lineCsv } from "./public/demo/dialogue-lines.js";

const data = path => JSON.parse(readFileSync(new URL(path, import.meta.url), "utf8"));
const gallery = new URL("../../tools/Slfx77.Multitool.ControlGallery/Assets/Samples/explore.json", import.meta.url);
const original = readFileSync(gallery, "utf8");
const actor = new Conversation();
const graph = actor.renderVals().topics;
const master = data("./public/demo/models/bethesda-dialogue-data.json");
const topics = Object.fromEntries(Object.entries(graph).map(([key, item]) => [
    key, {
        title: item.name,
        id: item.id ?? null,
        variants: (item.v ?? []).map(row => ({
            info: "0x" + row.info, lines: row.r, conditions: row.when, choices: row.links ?? null,
            flags: row.flags ?? null, emotion: row.emo ?? null, note: row.note ?? null, end: row.end ?? false
        }))
    }
]));

const variants = Object.values(topics).flatMap(t => t.variants);
assert.equal(variants.length, 19);
assert.equal(new Set(variants.map(v => v.info)).size, variants.length);
const defaults = topics.greet.variants[0].choices;
const missing = Object.keys(topics).filter(key => !topics[key].variants.length);
assert.deepEqual(missing.sort(), ["cracked", "mag", "ncr", "pins"]);
let compared = 0;
for (const [node, topic] of Object.entries(topics)) {
    for (const v of topic.variants) {
        assert.ok(v.lines.length);
        for (const key of v.choices ?? []) assert.ok(topics[key], key);
        for (const [kind] of v.conditions) assert.ok(["ok", "gtg", "?"].includes(kind), kind);
    }
    if (!topic.variants.length) continue;
    for (const world of ["new", "gtg"]) for (const assume of [false, true]) {
        const pick = t => t.variants.find(v => v.conditions.every(([k]) =>
            k === "ok" || (k === "gtg" && world === "gtg") || (k === "?" && assume)));
        const selected = pick(topic) ?? topic.variants[0];
        const assumed = Object.fromEntries(variants.map(v => [v.info.slice(2), assume]));
        for (const [r, text] of selected.lines.entries()) {
            actor.setState({ node, world, r, assume: assumed, blocked: false });
            const view = actor.renderVals();
            assert.equal(view.line, text, node);
            const last = r + 1 === selected.lines.length;
            const allowed = !last || selected.end ? [] :
                (selected.choices ?? defaults).filter(id => pick(topics[id])).map(id => topics[id].title);
            assert.deepEqual(view.choices.map(c => c.label), allowed, node);
            compared++;
        }
    }
}

for (const [name, count] of [["nv", 200], ["mw", 20]]) {
    const rows = master[name].flatMap(t => t.rows);
    assert.equal(rows.length, count);
    assert.ok(master[name].every(t => t.rows.length));
    assert.ok(rows.every(r => typeof r.n === "number" && Array.isArray(r.notes)));
}
const hiding = master.mw.find(t => t.name === "Fargoth's hiding place");
assert.deepEqual(hiding.rows.map(r => r.story).sort((a, b) => a - b), Array.from({ length: 10 }, (_, i) => i + 1));
assert.deepEqual(master.mw.flatMap(t => t.rows).filter(r => r.audio).map(r => r.audio), ["./models/morrowind-hello.mp3"]);

const fields = [["n","#"], ["story","Story order"], ["line","Line"], ["speaker","Speaker"]];
for (const [game, modes] of [["mw", ["Topics","Speakers","Journals"]],["nv",["Topics","Quests"]]]) {
    const source = master[game];
    const all = source.flatMap((t, i) => t.rows.map((_, j) => i + "/" + j));
    for (const mode of modes) {
        const seen = new Set();
        for (const { index, rows } of responseGroups(source, mode)) {
            const keys = new Set();
            for (const row of visibleLines(rows, fields, {sort:"n",desc:true,q:""})) {
                assert.ok(!keys.has(row.key));
                keys.add(row.key);
                const {key, ...entry} = row;
                assert.deepEqual(entry, source[index].rows[key]);
                seen.add(index + "/" + key);
            }
        }
        assert.deepEqual(seen, new Set(all));
    }
}
const journals = responseGroups(master.mw,"Journals");
assert.ok(journals.some(g=>g.label==="MS_Lookout"&&g.topic.name==="Greeting 5"&&g.rows.length===2));
assert.ok(journals.some(g=>g.label==="MS_FargothRing"&&g.topic.name==="ring"));
const hello = journals.find(g=>g.topic.name==="Hello");
assert.equal(hello.label,"No journal shown");
assert.equal(hello.rows[0].n,3256);
const fargoth = responseGroups(master.mw).find(g=>g.topic===hiding);
const storyRows = visibleLines(fargoth.rows, fields, {q:"",sort:"story",desc:false});
assert.deepEqual(storyRows.map(r=>r.story),[1,2,3,4,5,6,7,8,9,10]);
assert.equal(storyRows[3].n,1);
assert.equal(visibleLines(fargoth.rows, fields, {q:"no such speaker",sort:"n",desc:false}).length,0);
const selected = lineCsv([storyRows[3]], [fields[0],fields[1]]);
assert.equal(selected,'\uFEFF"#","Story order"\r\n"1","4"');
assert.equal(lineCsv([{line:'A "quoted", line'}],[fields[2]]),'\uFEFF"Line"\r\n"A ""quoted"", line"');

const phases = master.scene;
assert.equal(phases.length, 11);
let slots = 0;
for (const [i, phase] of phases.entries()) {
    assert.equal(phase.number, i);
    for (const reply of phase.choices) {
        assert.ok(reply.labels.length && reply.lines.length);
        for (const text of reply.lines) {
            const target = /^(?:\(no answer\), )?then phase (\d+)$/.exec(text);
            if (target) assert.ok(phases[Number(target[1])], text);
        }
        for (const sex of ["M", "F"]) {
            const other = sex === "M" ? "F" : "M";
            const shown = reply.lines.filter(s => !s.startsWith("You [" + other + "]") && !s.startsWith("[" + other + "]"));
            assert.ok(shown.length);
            assert.ok(reply.labels[sex === "F" && reply.labels.length > 1 ? 1 : 0]);
        }
        slots++;
    }
}
assert.equal(slots, 20);
assert.equal(phases[8].choices.find(c => c.slot === "Question").challenge, 4);
if (process.argv.includes("--sync")) {
    const start = original.indexOf('  "topics": ');
    const end = original.indexOf('  "findings": ', start);
    assert.ok(start > 0 && end > start);
    const block = JSON.stringify({ topics }, null, 2).slice(2, -2);
    const revised = original.slice(0, start) + block + ",\n" + original.slice(end);
    assert.deepEqual(JSON.parse(revised), { ...JSON.parse(original), topics });
    writeFileSync(gallery, revised);
}
assert.deepEqual(JSON.parse(readFileSync(gallery, "utf8")).topics, topics);
console.log("Goodsprings · " + compared + " board response and reply cases match the projected topics.");
console.log("Lines · 200 New Vegas, 20 Morrowind. Scene · 11 phases, 20 reply slots, both player variants.");

// Menu names recur across different files. Resolve each callback in its own script.
const scripts = data("./public/demo/models/mobile-dialogue.json");
assert.deepEqual(scripts.map(s => s.pages.filter(p => !p.end).length), [11, 9, 4]);
for (const script of scripts) {
    const pages = new Map(script.pages.map(p => [p.key, p]));
    assert.equal(pages.size, script.pages.length);
    assert.equal(pages.get(script.start)?.end, false);
    for (const page of script.pages) {
        for (const { target } of page.lines) {
            if (target) assert.ok(pages.has(target), script.title + " missing " + target);
        }
    }
}
const [temple, rescue, prototype] = scripts.map(s => Object.fromEntries(s.pages.map(p => [p.key, p])));
const targets = p => p.lines.map(l => l.target).filter(Boolean);
assert.deepEqual(targets(temple["temple-Init-3"]), ["temple-MoreResponse"]);
assert.ok(temple["temple-MoreResponse"].actions.includes("GetPlayer().StatModGold(500);"));
assert.deepEqual(targets(temple["temple-YesResponse"]), ["temple-WhereResponse", "temple-MenuQuit"]);
assert.equal(temple["temple-MenuQuit"].end, true);
assert.deepEqual(targets(rescue["rescue-MenuQuit"]), ["rescue-MenuQuit2"]);
assert.equal(rescue["rescue-MenuQuit2"].end, true);
assert.deepEqual(targets(prototype["psp-0"]), ["psp-1", "psp-2"]);
assert.deepEqual(targets(prototype["psp-2"]), ["psp-3", "psp-3"]);
assert.deepEqual(scripts[2].pages.map(p => p.nextTalk), ["255", "1", "255", "3"]);
console.log("Mobile dialogue · 20 Shadowkey pages and four PSP states. All reply targets resolve.");
