// SPDX-License-Identifier: 0BSD
// node collect-travels-saves.mjs <Bethesda TRV-SAVES directory> [output file]
// Only the four decoded field lists are used. No save bytes or machine-local paths are copied.
import {readFileSync,writeFileSync} from "node:fs";
import {join} from "node:path";
import assert from "node:assert/strict";
const read=name=>readFileSync(join(process.argv[2],name),"utf8").replace(/^\uFEFF/,"").replaceAll("\r","");
const key=row=>JSON.stringify(row).replaceAll(" ","");
// ClassicSaveSlotRecord assigns domain 7C to the path under the source.
// A directly opened save instead uses its metadata filename as both name and editor ID.
function formId(path){
  assert.match(path,/^[ -~]+$/);
  let hash=2166136261;
  for(const c of path.toUpperCase())hash=Math.imul(hash^c.charCodeAt(0),16777619);
  return (0x7c000000|((hash^(hash>>>16))&0xffffff)).toString(16).toUpperCase();
}
const catalog=[];
for(const [name,report,total] of [["Stormhold","stormhold-regression",339],["Dawnstar","production-report",800]]){
  const id=name.toLowerCase();
  const rows=read("dawnstar-20261210/"+report+"/save_fields.csv").trimEnd().split("\n");
  assert.equal(rows.shift(),"Section,Field,Value");
  const grouped=new Map();
  const original=rows.map(line=>{
    const cells=Array.from((line+",").matchAll(/(?:"((?:[^"]|"")*)"|([^,"]*)),/g),m=>(m[1]??m[2]).replaceAll('""','"'));
    assert.equal(cells.length,3);
    const [title,field,value]=cells;
    if(!grouped.has(title))grouped.set(title,[]);
    grouped.get(title).push([field,value]);
    return cells;
  });
  assert.equal(original.length,total);
  const slots=[];
  for(const file of ["integrated-b170b00c-save-cli/windows-"+id+".txt","freej2me-retention-20261210/"+id+"-redone-save-decode.txt"]){
    const [intro,...groups]=read(file).trimEnd().split("\n\n");
    const filename=intro.replaceAll("\n","").split("\\").at(-1);
    assert.match(filename,/^[a-z0-9_]+\.rms$/);
    const path="save/rms/"+(id==="stormhold"?"The Elder Scrolls":"DawnStar")+"/"+filename;
    const decoded=[];
    for(const group of groups){
      const [title,...lines]=group.split("\n");
      assert(grouped.has(title));
      for(const line of lines){
        const i=line.indexOf(": ");
        if(i!==-1)decoded.push([title,line.slice(0,i),line.slice(i+2)]);
        else decoded.at(-1)[2]+=line;
      }
    }
    const get=(title,field)=>decoded.find(r=>r[0]===title&&r[1]===field)[2];
    const store=get("Save","Store"),modified=get("Save","Last modified"),cell=get("Place","Cell");
    assert.match(store,/^es_gamestate\d+$/);
    // The retained second visit changes only these three values. Refuse to share any other differing field.
    const expected=original.map(([section,field,value])=>[section,field,
      section==="Save"&&field==="Store"?store:section==="Save"&&field==="Last modified"?modified:
      section==="Place"&&field==="Cell"?cell:value]);
    assert.deepEqual(decoded.map(key).sort(),expected.map(key).sort());
    if(!slots.length)assert.deepEqual(original,expected);
    slots.push({store,modified,cell,path,formId:formId(path),fileId:formId(filename)});
  }
  slots.sort((a,b)=>b.modified.localeCompare(a.modified));
  assert(slots[0].modified>slots[1].modified&&slots[0].store!==slots[1].store);
  assert.equal(new Set(slots.map(s=>s.formId)).size,slots.length,"Unexpected record ID collision");
  catalog.push({id,name,slots,sections:Array.from(grouped,([title,fields])=>({title,fields}))});
  console.log(name,slots.length+" slots × "+total+" fields,",grouped.size+" sections");
}
writeFileSync(process.argv[3]||"public/demo/models/travels-saves.json",JSON.stringify(catalog)+"\n");
