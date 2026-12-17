// SPDX-License-Identifier: 0BSD
// Run against the private source directory before packing the review.
import assert from "node:assert/strict";
import {createHash} from "node:crypto";
import {readFileSync} from "node:fs";
import {join} from "node:path";
import {gunzipSync} from "node:zlib";
import {stageScriptRecords} from "./hosted/script-records.mjs";
import {scriptBlock} from "./public/demo/script-records.js";

const root=process.argv[2];
assert(root,"check-script-records.mjs <private-public>");
const read=file=>readFileSync(join(root,file));
stageScriptRecords(read,(file,generated)=>{
  assert.equal(read(file).toString("utf8"),generated,"Regenerate the private script index");
  const {report,rows}=JSON.parse(generated);
  const body=gunzipSync(read("demo/models/reports/"+report)).toString("utf8").replaceAll("\r\n","\n");
  const digest=createHash("sha256");
  for(const row of rows){
    const source=scriptBlock(body,row,"source");
    const hex=scriptBlock(body,row,"compiled").replace(/\s/g,"");
    assert.equal(hex.length,2*row.size,row.id);
    assert(scriptBlock(body,row,"decompiled").length,row.id);
    digest.update(source).update(hex);
  }
  // Original SCTX text including CRLFs, followed by uppercase SCDA hex, in report order.
  assert.equal(digest.digest("hex"),"f008af8f0b350c05adc693cf1291a20d3a0e87b27b1bc8e062d282789e068038");
  console.log("Verified the index, source and compiled bytes of all",rows.length,"New Vegas scripts.");
});
