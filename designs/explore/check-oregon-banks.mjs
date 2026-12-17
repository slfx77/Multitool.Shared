// SPDX-License-Identifier: 0BSD
// Synthetic, mono DLS test bank. No game files or Windows sound bank required.
import assert from "node:assert/strict";
import { readBank } from "./public/demo/oregon-banks.js";
import { renderSong } from "./public/demo/oregon-midi.js";

const words=(width,values)=>{
  const buffer=Buffer.alloc(width*values.length);
  values.forEach((n,i)=>buffer.writeUIntLE(n<0?n+2**(width*8):n,width*i,width));
  return buffer;
};
const u16=(...v)=>words(2,v),u32=(...v)=>words(4,v);
function chunk(tag,...parts){
  const data=Buffer.concat(parts);
  return Buffer.concat([Buffer.from(tag),u32(data.length),data,Buffer.alloc(data.length%2)]);
}
const group=(tag,...parts)=>chunk("LIST",Buffer.from(tag),...parts);
const wsmp=(root,cents,size=20)=>chunk("wsmp",u32(size),u16(root,cents),u32(0,0,1,16,0,100,400));
function bank({depth=16,width=depth/8,truncate=false,header=20,index=0,region=null}={}){
  const cycle=Array.from({length:600},(_,i)=>Math.sin(i*Math.PI/50));
  const samples=depth===16?u16(...cycle.map(x=>Math.round(25000*x))):Buffer.from(cycle.map(x=>128+100*x));
  const wave=group("wave",chunk("fmt ",u16(1,1),u32(44000,44000*width),u16(width,depth)),
    wsmp(69,0,header),chunk("data",truncate?samples.subarray(1):samples));
  const rgn=group("rgn ",chunk("rgnh",u16(0,127,0,0,0,0)),
    chunk("wlnk",u16(0,0),u32(1,index)),...(region?[region]:[]));
  const instrument=group("ins ",chunk("insh",u32(1,0,110)),group("lrgn",rgn));
  const raw=chunk("RIFF",Buffer.from("DLS "),chunk("colh",u32(1)),
    group("lins",instrument),chunk("ptbl",u32(8,1,0)),group("wvpl",wave));
  return readBank("test.DLS",Uint8Array.from(raw).buffer);
}

for(const depth of [8,16]){
  const candidate=bank({depth});
  const zone=candidate.match(110,69,105);
  assert.deepEqual([zone.root,zone.tune,zone.a,zone.b],[69,0,100,500]);
  const song={frames:44100,notes:[[0,44100,110,69,105,120,64]]};
  const wav=await renderSong(song,candidate,new AbortController().signal);
  const pcm=new Int16Array(await wav.arrayBuffer(),44);
  let cycles=0;
  for(let i=2;i<pcm.length;i+=2)if(pcm[i-2]<=0&&pcm[i]>0)cycles++;
  assert.equal(cycles,440,"A4 must play at 440 Hz for one second");
}
const override=bank({region:wsmp(54,-28)}).match(110,69,127);
assert.deepEqual([override.root,override.tune],[54,-28]);
for(const invalid of [{header:19},{header:40},{width:1},{truncate:true},{index:1}])
  assert.throws(()=>bank(invalid),/Invalid/);
console.log("DLS pitch, looping, region overrides, PCM alignment and wave links passed.");
