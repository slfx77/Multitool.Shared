// SPDX-License-Identifier: 0BSD
import assert from "node:assert/strict";

// A fresh browser page with the private fixtures, in Windows Sandbox.
// Validate the authored strings, not the browser's whitespace-normalized rendering.
export async function checkAweDialogue(page, demo) {
  const stage = page.locator(".awe-conversations");
  const current = stage.locator("tr.current");
  const region = stage.locator(".operation-table");
  const spoken = stage.locator(".awe-spoken");
  const when = stage.locator(".awe-when");
  const fields = stage.locator(".awe-dialogue-fields");
  const inspector = stage.locator(".review-inspector");
  const button = name => stage.getByRole("button", { name, exact: true });
  const folder = "#dialogue/jimmy/lights/table/";
  const archive = "#awe-archive/jimmy/employee/dialogue/table/";
  const front = folder + "topic%3A2/line%3A1%3A1";
  const intro = archive + "topic%3A0/line%3A0%3A17/scene%3A0%3A0";
  const long = archive + "topic%3A73/line%3A21%3A12/scene%3A21%3A0";
  const open = async route => {
    await page.goto("about:blank");
    await page.goto(demo + route);
    await current.waitFor();
    await page.evaluate(() => document.fonts.ready);
    await page.waitForTimeout(250);
  };
  async function fits(width, height) {
    await page.setViewportSize({ width, height });
    await page.waitForTimeout(250);
    const info = await stage.evaluate(root => {
      const table = root.querySelector(".operation-table");
      const cells = root.querySelectorAll("tbody td, tbody button, .awe-dialogue-reading p");
      return {
        outside: document.documentElement.scrollWidth - innerWidth,
        clipped: [...cells].filter(e => e.clientWidth && (e.scrollWidth > e.clientWidth + 1 ||
          e.scrollHeight > e.clientHeight + 1)).map(e => e.textContent.slice(0, 70)),
        overflow: table.scrollWidth - table.clientWidth,
        scroll: getComputedStyle(table).overflowX,
      };
    });
    assert(info.outside <= 1, JSON.stringify({width,info}));
    assert.deepEqual(info.clipped, [], String(width));
    if (width >= 1280) assert(info.overflow <= 1, JSON.stringify({width,info}));
    if (info.overflow > 1) assert.equal(info.scroll, "auto");
  }
  await page.setViewportSize({ width: 1280, height: 1440 });
  await open(front);
  assert.equal(await spoken.textContent(), "Welcome to Barg-N-Mart...");
  await inspector.getByText("Matched", { exact: true }).first().waitFor();
  assert.equal(await stage.locator("tr[data-line]").count(), 18);
  await fits(1280,1440);
  const audio = await inspector.locator(".awe-voice").first().elementHandle();
  await button("Fields").click();
  await fields.waitFor();
  assert(page.url().endsWith("/fields"));
  assert((await fields.textContent()).includes("BM_Front"));
  await button("Selected line").click();
  assert(!page.url().endsWith("/fields"));
  assert(await audio.evaluate(e => e.isConnected));
  await stage.locator('tr[data-line="line:1:2"] button').focus();
  await page.keyboard.press("Enter");
  assert.match(await spoken.textContent(), /whipped cream/);
  assert.equal(await current.getAttribute("data-line"), "line:1:2");
  assert.match(await when.textContent(), /setchar sb, anima confused2/);
  await button("Speaker").click();
  assert.equal(await stage.locator("th[aria-sort]").getAttribute("aria-sort"), "ascending");
  assert.equal(await current.getAttribute("data-line"), "line:1:2");
  const grip = stage.getByRole("separator", {name:"Resize Speaker"});
  const speakerWidth = () => stage.locator('th[data-key="speaker"]').evaluate(e => e.offsetWidth);
  const w = await speakerWidth();
  await grip.press("ArrowRight");
  assert((await speakerWidth()) > w);
  await grip.press("Enter");
  const menu = stage.locator(".dialogue-columns");
  await menu.locator("summary").click();
  for (const name of ["ID", "Then", "Voice"]) await menu.getByLabel(name,{exact:true}).check();
  await page.keyboard.press("Escape");
  assert.equal(await stage.locator("th:visible").count(), 7);
  assert.equal(await current.locator("td").last().textContent(), "line:1:2");
  assert(await region.evaluate(e => e.scrollWidth > e.clientWidth));
  await current.locator("td").nth(3).click({button:"right"});
  await page.getByRole("button", {name:"Copy cell", exact:true}).waitFor();
  await page.locator(".cell-copy-menu button").last().click();
  console.log("PASS audio retained, selected fields, keyboard selection, sort, resize, columns and copy menu");
  await open(archive + "topic%3A0/line%3A0%3A7/scene%3A0%3A0/fields");
  await fields.waitFor();
  assert.equal(await inspector.isVisible(), false);
  assert.match(await fields.textContent(), /em[o]explain/i);
  await button("Selected line").click();
  assert.match(await when.textContent(), /Povent: anim sb emoexplain/);
  await open(long);
  assert.equal((await spoken.textContent()).length,222);
  assert.equal(await spoken.textContent(),await current.locator("button").textContent());
  await fits(1280,1440);
  assert(await current.evaluate(row => {
    const box = row.getBoundingClientRect();
    const region = row.closest(".operation-table");
    return box.top >= region.querySelector("thead").getBoundingClientRect().bottom - 1 &&
      box.bottom <= region.getBoundingClientRect().bottom + 1;
  }));
  await open(intro);
  assert.equal(await current.getAttribute("data-line"), "line:0:17");
  await button("Collapse lines A").click();
  assert.equal(await stage.locator("tr[data-line]").count(), 0);
  await button("Expand lines A").click();
  assert.equal(await current.getAttribute("data-line"), "line:0:17");
  await stage.getByRole("searchbox").fill("c1l2s1.sb2");
  assert.match(await stage.locator(".awe-dialogue-tree").innerText(), /c1l2s1/);
  await stage.getByRole("combobox").selectOption("1");
  assert.equal(await region.isVisible(), false);
  assert.equal(await spoken.isVisible(), false);
  await stage.locator(".awe-dialogue-tree .awe-tree-label").filter({hasText:/^A\s*\(/}).first().click();
  await button("Expand lines A").click();
  await stage.locator("tr[data-line] button").first().click();
  assert.match(page.url(), /speaker\//);
  await spoken.waitFor();
  await open(archive + "topic%3A17/line%3A3%3A26/scene%3A3%3A1");
  assert.equal(await spoken.textContent(),"—");
  assert.equal(await when.textContent(),"No conditions listed.");
  await open(folder + "topic%3A167/line%3A27%3A18");
  assert.equal((await when.textContent()).length, 198);
  assert.match(await when.textContent(), /wait 6, terminate/);
  for (const width of [2560,1280,1272,1271,1080,853,751,750,390,320]) {
    await fits(width,width>=1280?1440:844);
  }
  console.log("PASS archive and folder, restored Fields, hidden voice, retained row, browse modes, empty text, full lines and conditions, responsive geometry");
}

// Check both projections against the source fields before testing their presentation.
export async function checkDialogueSources(publicDirectory) {
  const {readFile} = await import("node:fs/promises");
  const {join} = await import("node:path");
  const {gunzipSync} = await import("node:zlib");
  for (const [sample, count, topics] of [["lights",3148,449],["employee",1342,160]]) {
    const file = join(publicDirectory,"demo","models","awe-folder-dialogue",sample+".json.gz");
    const model = JSON.parse(gunzipSync(await readFile(file)));
    const rows = Object.values(model.lines);
    assert.equal(rows.length,count);
    assert.equal(Object.keys(model.topics).length,topics);
    for (const row of rows) {
      const raw = new Map(row.sections.flatMap(section => section.fields.map(f => [f.label,f.value])));
      assert.equal(row.text,raw.get("Line") ?? "",row.key);
      assert.equal(row.text,row.spokenText,row.key);
      assert.equal(row.id,row.key);
      assert.equal(row.numberText,String(row.source.index));
      assert.equal(row.when ?? "",row.conditions.map(c => c.label + ": " + raw.get(c.label)).join("\n"),row.key);
      assert.equal(row.when ?? "",row.conditions.map(c => c.text).join("\n"),row.key);
      assert(model.topics[row.topic].rowKeys.includes(row.key));
      assert.equal(row.source.supportsVoice,sample==="lights");
      assert(!row.then && !row.voice,"Check the initial column choices for populated data.");
    }
    console.log("PASS",sample,count,"identities, source lines, conditions and voice availability");
  }
}
