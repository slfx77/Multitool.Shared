// SPDX-License-Identifier: 0BSD
import assert from "node:assert/strict";

// Exercise the same menus and conditions as capture-native.ps1, plus the
// single-file source, script navigation and compact window sizes.
export async function checkMenuLayouts(page,demo){
  const path="#layouts/t2/thug2-pc/",root=page.locator(".qb-layouts");
  const title=root.locator(".review-inspector>h2"),info=root.locator(".qb-detail");
  const rows=root.locator(".qb-items button"),status=root.locator(".review-stage footer");
  const mode=root.getByLabel("Menu view",{exact:true});
  const find=root.getByLabel("Find in menus");
  const menu=root.locator(".qb-menu-list button");
  const link=name=>page.getByRole("link",{name,exact:true}).first();
  const flag=name=>root.getByLabel(name,{exact:true});
  const navigate=async hash=>{await page.goto(demo+path+hash);await title.waitFor()};
  const waitName=name=>page.waitForFunction(n=>document.querySelector(".qb-layouts .review-inspector>h2")?.textContent===n,name);
  await page.setViewportSize({width:1280,height:1440});
  await navigate("folder");
  await waitName("SOUND OPTIONS");
  assert.equal(await menu.count(),9);
  assert.equal(await rows.count(),7);
  assert.match(await status.innerText(),/7 of 19 items shown · 1 unknown/);
  await root.getByLabel("Show as").selectOption({label:"Xbox"});
  assert.equal(await rows.filter({hasText:"ADJUST GAMMA"}).count(),1);
  assert.equal(await rows.filter({hasText:"SCREEN MODE"}).count(),0);
  await flag("Net game").check();
  assert.match(await status.innerText(),/4 of 19 items shown · 3 unknown/);
  await root.getByLabel("Game mode").selectOption({label:"Lobby"});
  assert.match(await status.innerText(),/4 of 19 items shown · 8 unknown/);
  await flag("Show hidden items").check();
  assert.equal(await rows.count(),19);
  await root.locator('[data-call="8"]').click();
  assert.match(await info.innerText(),/Condition false/);
  assert.equal(await page.locator("#platformBadge").innerText(),"PC");
  const saved=page.url();
  await page.reload();
  await waitName("SCREEN MODE");
  assert.equal(page.url(),saved);
  assert.equal(await flag("Net game").isChecked(),true);
  assert.match(await status.innerText(),/4 of 19 items shown · 8 unknown/);
  await root.locator('button[data-state="unresolved"]').first().click();
  assert.match(await info.innerText(),/Runtime state unknown/);
  await flag("Item outlines").check();
  await root.locator(".qb-round.outlined").waitFor();
  await mode.selectOption({label:"Authored list"});
  assert.equal(await rows.count(),19);
  await rows.first().click();
  await waitName("SAVE GAME");
  await find.fill("gamemenu_options.qb");
  assert.equal(await menu.count(),7);
  assert.equal(await title.innerText(),"SAVE GAME");
  await info.locator("summary").first().click();
  assert.match(await info.locator("pre").first().innerText(),/menu_save_game/i);
  await find.fill("nothing matches");
  assert.equal(await menu.count(),0);
  assert.equal(await info.innerText(),"");
  assert.equal(await rows.count(),0);
  await find.fill("cheats");
  assert.equal(await menu.count(),1);
  assert.match(await info.innerText(),/create_real_cheats_menu/);
  await find.fill("");
  await menu.filter({hasText:"create_options_menu"}).click();
  await rows.nth(3).click();
  await link("create_real_cheats_menu").click();
  await waitName("ADVANCED OPTIONS");
  assert.equal(await rows.count(),14);
  await navigate("folder/create_options_menu~0~list");
  await waitName("SAVE GAME");
  const source=page.url();
  await link("View bytes").click();
  await page.locator(".qb-bytes").waitFor();
  await link("Return to menu").click();
  await waitName("SAVE GAME");
  assert.equal(page.url(),source);
  await link("Open in Script Decompiler").click();
  await page.waitForURL(/#scripts\/t2\/thug2-pc\/gamemenu_options/);
  await link("Layouts").click();
  await waitName("SAVE GAME");
  assert.equal(page.url(),source);
  await root.getByRole("button",{name:"Menu header"}).click();
  await waitName("OPTIONS");
  assert.match(await info.innerText(),/Menu header/);
  await mode.selectOption({label:"Preview"});
  await root.locator(".qb-why summary").click();
  assert.match(await root.locator(".qb-why").innerText(),/SCREEN MODE/);
  await navigate("gamemenu_pause/create_pause_menu~header");
  await waitName("Pause");
  assert.equal(await menu.count(),2);
  assert.match(await status.innerText(),/of 39 items/);
  await mode.selectOption({label:"Authored list"});
  assert.equal(await rows.count(),39);
  await navigate("folder/create_options_menu~0~list");
  await waitName("SAVE GAME");
  // Exercise duplicate names by position, independently of the visibility projection.
  const catalog=await page.evaluate(async()=>{
    const {loadMenus}=await import("./thug2-layouts.js");
    return loadMenus();
  });
  assert.equal(catalog.length,9);
  let total=0;
  for(const builder of catalog){
    await menu.filter({hasText:builder.script}).click();
    const labels=builder.items.map(row=>row.caption||row.id||row.command);
    assert.deepEqual(await rows.allTextContents(),labels,builder.script);
    total+=labels.length;
    await root.getByRole("button",{name:"Menu header"}).click();
    assert.equal(await info.locator("details").count(),builder.headers.length);
    assert((await info.innerText()).includes(builder.script));
  }
  assert.equal(total,110);
  await navigate("gamemenu_options/create_options_menu~5~list");
  await waitName("SOUND OPTIONS");
  assert.equal(await menu.count(),7);
  assert((await info.innerText()).includes("create_pause_menu"));
  assert.equal(await info.getByRole("link",{name:"create_pause_menu"}).count(),0);
  console.log("PASS all 110 declarations, nine menu builders and both single-file scopes");
  await navigate("folder/create_options_menu~5");
  await waitName("SOUND OPTIONS");
  for(const width of [320,390,750,751,853,1024,1280,2560]){
    await page.setViewportSize({width,height:width<800?800:1440});
    for(const label of ["Preview","Authored list"]){
      await mode.selectOption({label});
      await page.evaluate(()=>new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve))));
      const layout=await root.evaluate(el=>{
        const heads=[...el.querySelectorAll(":scope > * > h2")].map(e=>e.getBoundingClientRect().top);
        const clipped=[document.documentElement,el,...el.querySelectorAll(".review-list,.review-stage,.review-inspector,.qb-menu-list,.qb-detail,.qb-stage,.qb-items,.qb-canvas,.qb-toolbar,.qb-options")].filter(e=>e.scrollWidth>e.clientWidth+1);
        return {spread:Math.max(...heads)-Math.min(...heads),clipped:clipped.map(e=>e.className)};
      });
      assert.deepEqual(layout.clipped,[],width+" "+label+" "+JSON.stringify(layout));
      if(width>750)assert(layout.spread<1,"Misaligned headings "+width);
    }
  }
  console.log("PASS menu conditions, authored items, search, source, builder, bytes, script return and eight widths");
}
