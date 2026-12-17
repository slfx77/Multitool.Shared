// SPDX-License-Identifier: 0BSD
// Two existing NMT renders of Santa Monica, captured with the same framing.
// Keep the images in the private review data, outside Shared's tracked source.
import assert from "node:assert/strict";
import {createHash} from "node:crypto";
import {readFileSync,mkdirSync,writeFileSync} from "node:fs";
import {join,resolve} from "node:path";
import {fileURLToPath} from "node:url";

const captures = {
  day:"b4a6c98e942cad14eb9f2155570aaf6d1f83030d09860ce06ddf7e01d4cf06cb",
  night:"26ce814c90f93e14000f05eb679f3f6a12f340027cdc936f97458e2ffc3f9a72",
};
export function stageWorldzone(folder,emit,prepared=false) {
  for(const [lighting,hash] of Object.entries(captures)){
    const data=readFileSync(prepared
      ? join(folder,"demo/models/neversoft-worldzone",lighting+".png")
      : join(folder,"after-"+lighting,"z_sm.png"));
    assert.equal(createHash("sha256").update(data).digest("hex"),hash,lighting);
    assert.equal(data.readUInt32BE(16),640);
    assert.equal(data.readUInt32BE(20),400);
    emit("demo/models/neversoft-worldzone/"+lighting+".png",data);
  }
}
if(process.argv[1] && resolve(process.argv[1])===fileURLToPath(import.meta.url)){
  const [folder,output]=process.argv.slice(2);
  assert(folder && output,"worldzone.mjs <thaw-ps2-tod> <review-public>");
  mkdirSync(join(output,"demo/models/neversoft-worldzone"),{recursive:true});
  stageWorldzone(folder,(path,bytes)=>writeFileSync(join(output,path),bytes));
}
