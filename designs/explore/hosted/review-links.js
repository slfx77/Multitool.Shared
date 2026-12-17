// SPDX-License-Identifier: 0BSD
// Re-evaluate on navigation even when an in-view control uses replaceState.
import {appForGame,applications} from "./applications.js";
const routes=/*SCREEN_ROUTES*/[];
const examples=/*SCREEN_EXAMPLES*/[];
const originParams=new URLSearchParams(location.search);
const requested=originParams.get("example");
const entry=examples.find(([slug,,hash])=>slug===requested && hash===location.hash);
const parts=hash=>hash.split("?")[0].slice(1).split("/");
function match() {
  const [raw,game,kind,tab]=parts(location.hash);
  const page=raw==="menu-asset"?"assets":raw;
  const app=(Object.hasOwn(applications,game)?game:appForGame(game))||document.querySelector("#application").value||"bethesda";
  return routes.find(([name,hash])=>{
    if(name!==app)return false;
    const [view,,example,panel]=parts(hash);
    if(page!==view)return false;
    if(page==="assets"&&app==="awe")return example===(["meshes","textures","sounds","archive"].includes(kind)?kind:"archive");
    if(page==="file"||page==="awe-archive")return panel===(tab||"overview");
    return true;
  });
}
const openedView=match()?.[2];
let reviewing=!!entry;
function sync() {
  const current=match();
  const dest=new URL("/",location.origin);
  // An example can open another view, e.g. a Records link into Assets.
  // Actors and Raw View normalize their address with replaceState after
  // loading. Keep the example until navigation, including on pointerdown.
  const sameView=openedView && current?.[2]===openedView;
  const source=reviewing && (sameView || entry[2]===location.hash) ? entry : null;
  if(source){
    dest.searchParams.set("shot",source[1]);
    dest.searchParams.set("example",source[0]);
  }else if(current)dest.searchParams.set("shot",current[2]);
  if(originParams.get("compare")==="1" && originParams.get("shot")===dest.searchParams.get("shot")
    && (!requested||source)){
    for(const key of ["source","compare","scale","snapshot"]){
      if(originParams.has(key))dest.searchParams.set(key,originParams.get(key));
    }
  }
  for(const link of document.querySelectorAll("[data-review]"))link.href=dest;
  if(source||current)dest.searchParams.set("feedback","1");
  for(const link of document.querySelectorAll("[data-feedback]")){
    link.href=dest;
    link.hidden=!current&&!source;
  }
}
window.addEventListener("hashchange",()=>{
  reviewing=entry?.[2]===location.hash;
  requestAnimationFrame(sync);
});
window.addEventListener("load",sync);
new MutationObserver(sync).observe(document.querySelector("#views"),{childList:true});
document.querySelector(".application-bar").addEventListener("pointerdown",sync,true);
document.addEventListener("focusin",e=>{if(e.target.matches("[data-review],[data-feedback]"))sync()});
sync();
