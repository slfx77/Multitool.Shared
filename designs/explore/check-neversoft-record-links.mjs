// SPDX-License-Identifier: 0BSD
// node check-neversoft-record-links.mjs <private public directory>
import assert from "node:assert/strict";
import {readFile} from "node:fs/promises";
import {join} from "node:path";
import {discIndex,discHref,revealDiscFile} from "./public/demo/neversoft-record-links.js";
import {browseSource,cdCatalog,openFiles,setChecks} from "./public/demo/neversoft-file-data.js";
import {decodedGroups,decodedTree,visibleRecords} from "./public/demo/neversoft-data.js";

const dir=join(process.argv[2]||process.env.MULTITOOL_DESIGN_PUBLIC||"public","demo","models");
globalThis.fetch=async url=>{
  const path=url.match(/^\.\/models\/neversoft-files\/(catalog\.json|payload\.gz)$/);
  assert(path,url);
  return new Response(await readFile(join(dir,"neversoft-files",path[1])));
};
const files=(await cdCatalog()).files;
const direct=(path,size=1)=>({path,size});
const index=discIndex([direct("t2/a.psx"),direct("sm/a.psx"),direct("t2/empty.trg",0),
  {path:"t2/menu.pre/B.bmp",loose:"t2/menu/B.bmp",size:10},
  {path:"t2/other.pre/b.bmp",loose:"t2/other/b.bmp",size:10},
  direct("t2/only.pre/deck.bmp")],"t2");
const field=(Value,Name="Geometry file")=>({Name,Value});
assert.equal(index(field("A.PSX")),"t2/a.psx");
assert.equal(index(field("a",""),true),"t2/a.psx");
assert.equal(index(field("CD\\menu\\b.bmp","Portrait file")),"t2/menu/B.bmp");
for(const row of [field("b.bmp"),field("deck.bmp"),field("other/a.psx"),field("empty.trg"),field("a.psx","Location")])
  assert.equal(index(row),undefined);

const order={column:"name",ascending:true};
for(const game of ["t2","sm"]){
  const data=JSON.parse(await readFile(join(dir,"neversoft-data",game+".json"),"utf8"));
  const resolve=discIndex(files,game);
  const groups=decodedGroups(data,true),roots=decodedTree(groups);
  const expanded=new Set(roots.flatMap(g=>[g.key,...g.children.filter(r=>r.children).map(r=>r.key)]));
  const rows=visibleRecords(roots,expanded,"",order).filter(r=>!r.row.children);
  assert.equal(rows.length,game==="t2"?1975:94);
  assert.equal(rows.length,new Set(rows.map(({row})=>row.key)).size);
  if(game==="t2"){
    const path=visibleRecords(roots,expanded,"Heads/1/0",order);
    assert.deepEqual(path.map(r=>r.depth),[0,1,2]);
    assert.equal(path.at(-1).row.key,"Heads/1/0");
    assert.equal(visibleRecords(roots,expanded,"no such sample!",order).length,0);
    assert.equal(visibleRecords(roots,new Set(),"",{column:"count",ascending:false})[0].row.count,1113);
  }
  const targets=[];
  function visit(fields,model=false){
    for(const item of fields){
      if(item.Children.length)visit(item.Children,item.Name==="Model files");
      else{
        const path=resolve(item,model);
        if(path)targets.push(path);
      }
    }
  }
  for(const {row} of rows)for(const section of row.sections)visit(section.Fields);
  assert.equal(targets.length,game==="t2"?22:0);
  if(game==="sm")continue;
  assert.equal(new Set(targets).size,19);
  assert.equal(targets.filter(path=>path.startsWith("t2/options/")&&path.endsWith(".bmp")).length,20);
  assert(targets.includes("t2/skhan.psx")&&targets.includes("t2/skhan_t.trg"));
  const source=browseSource("files",game);
  const session=await openFiles(source);
  const keep=session.root.children.find(row=>row.name==="skhan.psx");
  setChecks(session,keep,true);
  for(const path of targets){
    assert.equal(decodeURIComponent(discHref(path).split("/").at(-1)),path);
    assert.equal(await openFiles(source,true),session);
    session.query="previous filter";session.inspector=false;
    assert(revealDiscFile(session,path));
    assert.equal(session.focus.key,"CD/"+path.slice(3));
    assert.equal(session.level,session.focus.parent);
    assert(session.inspector&&session.tab===0&&!session.query&&session.checked.has(keep));
  }
  assert(revealDiscFile(session,"t2/ware.vab"));
  assert.equal(session.focus.sounds.length,18);
  assert.equal(new Set(session.focus.sounds.map(sound=>sound.name)).size,18);
  assert(session.focus.sounds.every(sound=>sound.rate>0));
  assert(session.checked.has(keep));
  const before=session.focus;
  for(const path of ["sm/skhan.psx","t2/options.pre/s2face5.bmp","t2/../skhan.psx","t2/not-there.trg"])
    assert.equal(revealDiscFile(session,path),false);
  assert.equal(session.focus,before);
}
console.log("Verified 1,975 THPS2 and 94 Spider-Man records, nested search, sorting, 22 links to 19 loose files, the 18-member VAB bank, selection retention and unavailable targets.");
