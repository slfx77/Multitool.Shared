// SPDX-License-Identifier: 0BSD
import assert from "node:assert/strict";
import {createHash} from "node:crypto";
import {gunzipSync} from "node:zlib";

// Only coarse, unsigned peak heights leave the private sample directory.
export function audioPeaks(read){
  const digest=bytes=>createHash("sha256").update(bytes).digest("hex");
  const peaks={};
  function add(key,row,bytes){
    const stride=row.bits/8;
    const samples=row.frames*row.channels;
    assert.ok([1,2].includes(stride)&&row.samples+samples*stride<=bytes.length);
    assert.equal(bytes.toString("ascii",8,12),"WAVE");
    const bins=Buffer.alloc(192);
    for(let i=0;i<samples;i++){
      const p=row.samples+i*stride;
      const level=stride===1?bytes[p]-128:bytes.readInt16LE(p)/256;
      const bin=Math.floor(i*bins.length/samples);
      bins[bin]=Math.max(bins[bin],Math.round(Math.abs(level)));
    }
    assert.equal(!bins.some(Boolean),key==="voicegamelogos-0.wav");
    peaks[key]=bins.toString("base64");
  }
  for(const row of JSON.parse(read("demo/models/awe-media/catalog.json"))){
    if(row.kind!=="sounds")continue;
    const bytes=read("demo/models/awe-media/"+row.file);
    assert.equal(digest(bytes),row.sha);
    add(row.file,row,bytes);
  }
  const data=JSON.parse(read("demo/models/awe-recovery/index.json"));
  const pack=gunzipSync(read("demo/models/awe-recovery/assets.gz"));
  assert.equal(digest(pack),data.sha256);
  for(const {path,rows} of data.sources){
    for(const row of rows){
      if(row.kind==="Wave"&&!row.silent&&!row.duplicate)
        add(path+"/"+row.offset,row,pack.subarray(row.start,row.start+row.length));
    }
  }
  assert.equal(Object.keys(peaks).length,11);
  return "export const audioPeaks="+JSON.stringify(peaks)+";\n";
}
