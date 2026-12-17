// SPDX-License-Identifier: 0BSD
// Call with a fresh Playwright page and the hosted review's /demo/index.html URL in the Sandbox.
import assert from "node:assert/strict";

export async function checkCatalog(page, demo) {
  const table = page.locator(".catalog-workspace table");
  const query = page.locator(".catalog-input input");
  const count = page.locator(".catalog-workspace .review-list > .review-muted").first();
  const identity = page.locator(".catalog-id");
  const bytes = page.locator(".catalog-content .original-bytes");
  const button = name => page.getByRole("button", { name, exact: true });
  const check = page.getByLabel("Check visible assets", { exact: true });
  const original = "OREGON32.DLL#type=id:0006&name=id:0005&language=0409";
  await page.setViewportSize({ width: 1280, height: 1440 });
  await page.goto(demo + "#overview/ot");
  await bytes.waitFor();
  await page.evaluate(() => document.fonts.ready);
  assert.equal(await identity.innerText(), original);
  assert.equal(await table.locator("tbody tr").count(), 19);
  const clipped = await table.locator("td, td button").evaluateAll(cells =>
    cells.filter(c => c.scrollWidth > c.clientWidth + 1 || c.scrollHeight > c.clientHeight + 1)
      .map(c => c.textContent));
  assert.deepEqual(clipped, []);

  // Do not send example data to the machine clipboard.
  await page.evaluate(() => Object.defineProperty(navigator, "clipboard", {
    configurable: true, value: { writeText: async value => { window.lastCatalogCopy = value; } },
  }));
  await button("Copy ID").click();
  assert.equal(await page.evaluate(() => window.lastCatalogCopy), original);
  const cell = table.locator("tbody tr").nth(2).locator("td").nth(1);
  const expected = await cell.textContent();
  await cell.click({ button: "right" });
  await button("Copy cell").click();
  assert.equal(await page.evaluate(() => window.lastCatalogCopy), expected);
  assert.equal(await identity.innerText(), original);

  const width = () => table.locator('[data-column="id"]').evaluate(e => e.offsetWidth);
  const grip = page.getByRole("separator", { name: "Resize Identity" });
  const initial = await width();
  await grip.press("ArrowRight");
  assert.equal(await width(), initial + 10);
  await grip.press("Enter");
  assert(await width() > initial + 10);
  assert(await table.evaluate(e => e.parentElement.scrollWidth > e.parentElement.clientWidth));
  await button("Bytes").click();
  const sizes = (await table.locator("tbody td:last-child").allTextContents()).map(Number);
  assert.deepEqual(sizes, [...sizes].sort((a, b) => a - b));

  const preview = await bytes.innerText();
  await query.fill("RcDataText");
  await check.check();
  assert.match(await count.innerText(), /3 visible · 3 checked/);
  await query.fill("no such identity");
  assert.match(await count.innerText(), /0 visible · 3 checked/);
  assert.equal(await identity.innerText(), original);
  assert.equal(await bytes.innerText(), preview);
  assert(await check.isDisabled());
  assert(await button("Extract original").isEnabled());
  assert(await button("Extract checked").isEnabled());
  await button("Show in catalog").click();
  assert.equal(await query.inputValue(), "");
  assert.equal(await table.locator("tr.active button").getAttribute("aria-label"), original);

  await page.goto(demo + "#overview/ot/folder");
  await page.waitForFunction(() => document.querySelector(".catalog-id")?.textContent === "GRUELING.MID");
  assert.match(await count.innerText(), /36 visible · 0 checked/);
  assert(await button("Extract original").isDisabled());
  await query.fill("EmbeddedWav");
  await check.check();
  assert(await button("Extract checked").isDisabled());
  await query.fill("Oregon.ini");
  await check.check();
  assert(await button("Extract checked").isEnabled());
  assert.match(await page.locator(".catalog-workspace .review-list").innerText(), /1 of 4 originals available/);
  await button("OREGON.INI").click();
  assert.equal(await identity.innerText(), "OREGON.INI");
  await bytes.waitFor();
  await page.goto("about:blank");
}
