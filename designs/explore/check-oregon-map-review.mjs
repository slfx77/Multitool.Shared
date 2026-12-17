// SPDX-License-Identifier: 0BSD
// Run against the staged private demo in Windows Sandbox.
import assert from "node:assert/strict";
export async function checkTrailMap(page,demo){
  const $=s=>page.locator(s), cmd=name=>page.getByRole("button",{name,exact:true});
  const map=$(".ot-canvas-wrap canvas"), strip=$(".ot-track"), key=$(".ot-route-key");
  const route=$('[aria-label="Trail route"]'), slider=$('[aria-label="Trail distance"]');
  const getRoute=()=>route.evaluate(e=>e.selectedIndex);
  const miles=async n=>assert.equal(await slider.inputValue(),String(n));
  const setMiles=n=>slider.evaluate((e,n)=>{e.value=n;e.dispatchEvent(new Event("input"));},n);
  const point=async(x,y)=>{
    const box=await map.boundingBox(), k=.9*Math.min(box.width/300,box.height/133);
    return {x:box.width/2+(x-150)*k,y:box.height/2+(y-66.5)*k};
  };
  await page.setViewportSize({width:1440,height:1080});
  const start=demo+"#maps/ot/oregon-folder/win95?preview=Travel&miles=933";
  await page.goto(start);
  await key.waitFor();
  await miles(933);
  assert.equal(await getRoute(),3);
  await cmd("Next stop").click();await miles(1058);
  await cmd("Previous stop").click();await miles(933);
  await strip.locator(".ot-via").first().hover();
  assert.match(await key.innerText(),/Fort Bridger.*94 miles/);
  const hit=async(x,y,expected,text)=>{
    const position=await point(x,y);
    await map.hover({position});
    assert.match(await key.innerText(),text);
    assert.equal(await strip.locator(".ot-linked").count(),1);
    await map.click({position});
    assert.equal(await getRoute(),expected);
    assert.equal(await strip.locator(".ot-linked").count(),0);
  };
  await hit(130,67,2,/Via Fort Bridger/);
  await cmd("Next stop").click();await miles(990);
  await cmd("Previous stop").click();await miles(933);
  await hit(62,10,0,/Via Fort Walla Walla/);
  await setMiles(1809);
  await cmd("Next stop").click();await miles(1864);
  await cmd("Previous stop").click();await miles(1809);
  await hit(135,59,1,/Bypass Fort Bridger/);
  await miles(1715);
  await hit(59,17,3,/Bypass Fort Walla Walla/);
  await miles(1715);
  await cmd("Next stop").click();await miles(1840);
  await strip.locator(".ot-via").last().press("Enter");await miles(1890);
  await strip.locator(".ot-direct").last().press("Space");await miles(1840);
  assert.equal(await getRoute(),3);
  const red=()=>map.evaluate(e=>{
    const pixels=e.getContext("2d").getImageData(0,0,e.width,e.height).data;
    let n=0;for(let i=0;i<pixels.length;i+=4)if(pixels[i]===255&&!pixels[i+1]&&!pixels[i+2])n++;
    return n;
  });
  await setMiles(0);const zero=await red();
  await setMiles(1940);assert((await red())>zero+250);
  assert(await cmd("Next stop").isDisabled());
  console.log("PASS four map choices, both keyboard directions, stop traversal, red trail");
  await cmd("Show map panel").click();
  const layer=page.getByRole("checkbox",{name:"Other routes"});
  await layer.uncheck();
  assert(await key.isHidden());
  await cmd("Hide map panel").click();
  await map.click({position:await point(130,67)});
  assert.equal(await getRoute(),3);
  await cmd("Show map panel").click();await layer.check();
  await cmd("Hide map panel").click();
  await setMiles(555);
  await map.click({position:await point(190,64)});
  assert.equal(await $(".ot-guide").getAttribute("href"),"#layouts/ot/13");
  await cmd("Zoom in").click();
  const selected=$(".ot-stop-list [aria-pressed=true]");
  const zoom=await $(".ot-map-scale").innerText();
  await $(".ot-guide").click();
  await $(".guidebook").waitFor();
  assert.equal(await $(".guidebook .review-stage h2").innerText(),"Chimney Rock");
  await $(".guidebook [data-guide-action=Next]").first().click();
  await page.getByRole("link",{name:"Back to map",exact:true}).click();
  await selected.waitFor();
  assert.equal((await selected.innerText()).trim(),"Chimney Rock");
  assert.equal(await $(".ot-map-scale").innerText(),zoom);
  await miles(555);
  const expected=[34,39,7,27,13,28,35,63,25,33,62,26,61,24,31,29,17,71];
  await route.selectOption({index:0});
  assert.equal(await $(".ot-stop-list button").count(),18);
  for(const [i,n] of expected.entries()){
    await $(".ot-stop-list button").nth(i).click();
    assert.equal(await $(".ot-guide").getAttribute("href"),"#layouts/ot/"+n);
  }
  await cmd("Clear selection").click();
  assert.equal(await $(".ot-guide").getAttribute("href"),"#layouts/ot");
  await route.selectOption({index:4});assert(await key.isHidden());assert(await slider.isHidden());
  await route.selectOption({index:3});assert(await key.isVisible());
  console.log("PASS layer toggle, no route, 18 guide targets, return to selected stop, mileage and zoom");
  await page.goto(demo+"#maps/ot/oregon-win31/win31");
  await map.waitFor();await page.waitForFunction(()=>!document.querySelector(".ot-commandbar select"));
  assert(await key.isHidden());assert(await strip.isHidden());
  await page.goto(demo+"#maps/ot/oregon-win95-map-file/win95");
  await slider.waitFor();assert(await strip.isHidden());assert(await key.isHidden());
  await page.goto(start);await key.waitFor();
  for(const width of [320,390,670,768,1024,1280,1440,2560]){
    await page.setViewportSize({width,height:960});
    await page.evaluate(()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r))));
    assert(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1),String(width));
    assert((await map.boundingBox()).height>60);
  }
  console.log("PASS Win 3.1, Win95 map only, eight widths");
}