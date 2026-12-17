// SPDX-License-Identifier: 0BSD
// node check-model-batch.mjs <private public directory>
import assert from "node:assert/strict";
import {readFile} from "node:fs/promises";
import {join} from "node:path";
import {planModels} from "./public/demo/bethesda-model-batch.js";

const root=process.argv[2]||process.env.MULTITOOL_DESIGN_PUBLIC||"public";
const {meshes}=JSON.parse(await readFile(join(root,"demo/models/bethesda-tools.json"),"utf8"));
assert.equal(meshes.length,6);
assert.equal(meshes.filter(m=>m.platform==="Xbox 360").length,3);
const inputs=meshes.map(m=>m.platform+"/"+m.path);
assert.equal(new Set(inputs).size,6);
assert.equal(new Set(inputs.map(p=>p.split("/").pop())).size,3);

let cases=0;
for(let mask=0;mask<64;mask++){
  const files=meshes.map((m,i)=>Object.freeze({...m,selected:!!(mask&(1<<i))}));
  for(const PreserveStructure of [true,false]){
    for(const OverwriteExisting of [true,false]){
      const plan=planModels(files,{PreserveStructure,OverwriteExisting});
      const chosen=inputs.filter((p,i)=>mask&(1<<i));
      assert.deepEqual(plan.map(p=>p.source),chosen);
      const paths=chosen.map(source=>PreserveStructure?source:source.split("/").pop());
      assert.deepEqual(plan.map(p=>p.output),paths);
      for(const [i,entry] of plan.entries()){
        assert.equal(entry.result,paths.indexOf(entry.output)!==i?
          (OverwriteExisting?"Would replace":"Would skip"):
          entry.source.startsWith("PC/")?"Already PC":"Planned");
      }
      cases++;
    }
  }
}
const duplicates=[
  {selected:true,path:"a/Test.NIF",platform:"Xbox 360"},
  {selected:true,path:"b/test.nif",platform:"Xbox 360"}
];
assert.deepEqual(planModels(duplicates,{PreserveStructure:false}).map(p=>p.result),["Planned","Would skip"]);
console.log("PASS",cases,"selection and output combinations plus case-insensitive name handling.");
