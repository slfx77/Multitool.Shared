// SPDX-License-Identifier: 0BSD
// node check-neversoft-level-renders.mjs
import assert from "node:assert/strict";
import {levelView} from "./public/demo/neversoft-level-render.js";
import {renderTerrain} from "./public/demo/neversoft-gba-render.js";

// A pixel buffer is the only browser type used by the software projection pass.
globalThis.ImageData ??= class {
  constructor(width,height){
    this.width=width;this.height=height;this.data=new Uint8ClampedArray(width*height*4);
  }
};

const presets=[
  ["n",0,90],["e",90,90],["s",180,90],["w",270,90],
  ["ne",45,30],["nw",135,30],["sw",225,30],["se",315,30],
  ["tri_ne",30,25.65891],["tri_nw",120,25.65891],["tri_sw",210,25.65891],["tri_se",300,25.65891]
];
const dot=(u,v)=>u.reduce((sum,n,i)=>sum+n*v[i],0);
const near=(a,b)=>assert(Math.abs(a-b)<1e-8,a+" != "+b);
for(const [i,[suffix,azimuth,elevation]] of presets.entries()){
  const input={projection:Math.floor(i/4),direction:i%4,size:1536};
  const v=levelView(input);
  assert.deepEqual([v.suffix,v.azimuth,v.elevation],["_"+suffix,azimuth,elevation]);
  // GlbRenderer first converts (X,Y,Z) to (X,-Z,Y), then rotates and projects.
  const a=azimuth*Math.PI/180,t=elevation*Math.PI/180;
  const [x,y,z]=[17,-13,5],p=[x,z,-y];
  near(dot(v.right,p),y*Math.cos(a)-x*Math.sin(a));
  near(dot(v.up,p),z*Math.cos(t)-(x*Math.cos(a)+y*Math.sin(a))*Math.sin(t));
  near(dot(v.eye,p),z*Math.sin(t)+(x*Math.cos(a)+y*Math.sin(a))*Math.cos(t));
  for(const size of [0,63,64.5,4097,NaN])assert.throws(()=>levelView({...input,size}));
  for(const size of [64,4096])assert.equal(levelView({...input,size}).size,size);
}

// Four corners of a 2:1 sheet, ordered north-up with a different texel per quadrant.
const sheet=y=>({positions:new Float32Array([0,y,2, 0,y,0, 1,y,0, 0,y,2, 1,y,0, 1,y,2]),
  uv:new Float32Array([0,0, 1,0, 1,1, 0,0, 1,1, 0,1])});
const art=new Uint8Array([10,0,0,255,20,0,0,255,30,0,0,255,40,0,0,255]);
// At azimuth 90 the native (screen X, screen Y) basis is (-X,-Z), a clockwise turn.
const north=[10,20,30,40],east=[30,10,40,20],south=[40,30,20,10],west=[20,40,10,30];
for(const [direction,corners] of [north,east,south,west].entries()){
  const view=levelView({projection:0,direction,size:96});
  const nearSheet=sheet(2),farSheet={positions:sheet(0).positions,color:[255,0,0]};
  const {width,height,data}=renderTerrain([nearSheet,farSheet],view,art,2,2);
  assert.deepEqual([width,height],direction%2?[48,96]:[96,48]);
  assert.deepEqual([0,width-1,width*(height-1),width*height-1].map(i=>data[i*4]),corners);
  assert(data.every((component,i)=>i%4!==3||component===255),"Unexpected hole inside the sheet");
}
const triangle={positions:sheet(0).positions.slice(0,9),color:[3,6,9]};
const v=levelView({projection:0,direction:0,size:64});
const pixels=renderTerrain([triangle],v,null,0,0).data;
// This triangle covers the top right, with the bottom left transparent.
assert.deepEqual([...pixels.slice(63*4,64*4)],[3,6,9,255]);
assert.equal(pixels.at(-64*4+3),0);
assert.throws(()=>renderTerrain([],v,null,0,0),/no visible surface/i);
console.log("PASS 12 Neversoft directions, filenames, size limits, UV corners, depth and transparent background.");
