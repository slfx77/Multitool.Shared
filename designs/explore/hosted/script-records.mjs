// SPDX-License-Identifier: 0BSD
// Index the existing GeckScriptWriter report once. Both readers use UTF-16
// offsets into the same LF-normalized text. No plugin or second source dump.
import assert from "node:assert/strict";
import {createHash} from "node:crypto";
import {readFileSync,writeFileSync} from "node:fs";
import {join,resolve} from "node:path";
import {fileURLToPath} from "node:url";
import {gunzipSync} from "node:zlib";

export function stageScriptRecords(read,emit){
  const root="demo/models/reports/";
  const report=JSON.parse(read(root+"catalog.json")).master.find(r=>r.name==="script_report.txt");
  assert.match(report.path,/^master\/\d+\.gz$/);
  const bytes=gunzipSync(read(root+report.path));
  assert.equal(createHash("sha256").update(bytes).digest("hex"),report.sha256);
  const text=bytes.toString("utf8").replaceAll("\r\n","\n");
  const heads=[...text.matchAll(/^={80}\n +SCPT: .+\n={80}\n/gm)];
  assert.equal(heads.length,2576);
  const ids=new Set();
  let total=0;
  const rows=heads.map((header,i)=>{
    const start=header.index+header[0].length;
    const body=text.slice(start,heads[i+1]?.index??text.length);
    const meta=Object.fromEntries(body.split("\n\n",1)[0].split("\n").map(line=>{
      const colon=line.indexOf(":");
      assert(colon>0,line);
      return [line.slice(0,colon),line.slice(colon+1).trim()];
    }));
    const id=meta.FormID.slice(2),editor=meta["Editor ID"],type=meta.Type;
    assert(/^[\dA-F]{8}$/.test(id)&&!ids.has(id)&&editor&&type);
    ids.add(id);
    const variables=Number(meta.Variables),references=Number(meta["Ref Objects"]);
    const size=Number(meta["Compiled Size"].replaceAll(",","").split(" ")[0]);
    assert([variables,references,size].every(Number.isSafeInteger),id);
    const ranges={};
    // Source and decompiled lines carry a two-space report margin, even when blank.
    for(const [name,label] of [["source","Source (SCTX)"],["decompiled","Decompiled (SCDA)"],
        ["compiled","Raw Bytecode (SCDA) - "+size+" bytes"],["variables","Variables"],["objects","Referenced Objects"]]){
      const key="\n"+label+":\n",pos=body.indexOf(key);
      if(pos<0)continue;
      const from=pos+key.length;
      let to=body.indexOf("\n",from);
      while(to>=0&&body.startsWith("  ",to+1))to=body.indexOf("\n",to+1);
      assert(to>from&&body.startsWith("  ",from),id);
      ranges[name]=[start+from,start+to];
    }
    const external=body.match(/^External Variable: .+(?:\nExternal Variable: .+)*/m);
    if(external)ranges.external=[start+external.index,start+external.index+external[0].length];
    assert(ranges.source&&ranges.decompiled&&ranges.compiled,id);
    const hex=text.slice(...ranges.compiled).split("\n");
    let count=0;
    for(const line of hex){
      assert.equal(parseInt(line.slice(2,6),16),count,id);
      const pairs=line.slice(8,57).trim().split(/ +/);
      assert.equal(pairs.length,Math.min(size-count,16),id);
      assert(pairs.every(pair=>/^[\dA-F]{2}$/.test(pair)),id);
      count+=pairs.length;
    }
    assert.equal(count,size,id);
    total+=size;
    const facts=Object.entries(meta).filter(([key])=>["Is Compiled","Source","Endianness","Bytecode Order","Owner Quest","Quest Delay"].includes(key));
    return {id,editor,type,variables,references,size,ranges,facts};
  });
  assert.equal(total,848781);
  assert.equal(rows.find(r=>r.id==="000B160B").editor,"BooneSCRIPT");
  emit("demo/models/new-vegas-scripts.json",JSON.stringify({report:report.path,sha256:report.sha256,rows})+"\n");
}
if(process.argv[1]&&resolve(process.argv[1])===fileURLToPath(import.meta.url)){
  const root=process.argv[2];
  assert(root,"script-records.mjs <private-public>");
  stageScriptRecords(p=>readFileSync(join(root,p)),(path,data)=>{
    writeFileSync(join(root,path),data);
    console.log("Verified 2,576 scripts and 848,781 compiled bytes. Wrote",path);
  });
}
