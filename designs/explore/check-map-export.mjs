// SPDX-License-Identifier: 0BSD
// node check-map-export.mjs [public-directory]
import assert from "node:assert/strict";
import {inflateSync,crc32} from "node:zlib";
import {readFile} from "node:fs/promises";
import {resolve} from "node:path";
import {gridPlan,mapTiles,scaleEdge,exteriorBounds,tilePng} from "./public/demo/bethesda-map-plan.js";

const grid=[-65,64,-65,271],land=[-64,63,-64,64];
const world=gridPlan(grid,0,4096,false);
assert.deepEqual([world.width,world.height,world.manifest.pixelsPerCell],[1560,4044,12]);
assert.deepEqual([.25,.5,1,2,4].map(k=>scaleEdge(world,k)),[2696,5392,11121,22242,44484]);
const texture=gridPlan(land,3,4096,true,2048);
assert.deepEqual([.25,.5,1,2,4].map(k=>scaleEdge(texture,k)),[4257,8514,17028,34056,68112]);
assert.deepEqual([texture.width,texture.height,texture.count],[3968,3999,4]);
assert.equal(gridPlan(grid,0,44484,false).height,16176);
assert.equal(gridPlan(grid,0,44484,true).height,44484);
assert.equal(gridPlan(land,3,131072,true).manifest.pixelsPerCell,1016);
assert.equal(gridPlan(land,4,131072,true).manifest.pixelsPerCell,132);
assert.equal(gridPlan([0,5,0,2],3,131072,true).manifest.pixelsPerCell,1056);
assert.deepEqual(exteriorBounds([[0,1,2,null,null],[0,1,2,0,-3],[0,1,2,-1,7]]),[-1,0,-3,7]);
assert.equal(exteriorBounds([]),null);
for(const edge of [NaN,0,31,32.4,131073])assert.throws(()=>gridPlan(grid,1,edge,true));
assert.throws(()=>gridPlan(null,1,64,false));
const entries=[...mapTiles(texture,"Mojave")];
assert.deepEqual(entries.map(t=>[t.file,t.gridX0,t.gridY0,t.imageW,t.imageH]),[
  ["Mojave_r0_c0.png",-64,-64,2046,2046],["Mojave_r0_c1.png",2,-64,1922,2046],
  ["Mojave_r1_c0.png",-64,2,2046,1953],["Mojave_r1_c1.png",2,2,1922,1953]
]);

// Unpack RGB using independent zlib, then stitch by physical cell bounds.
function png(bytes){
  assert.equal(bytes.toString("hex",0,8),"89504e470d0a1a0a");
  let w,h,end=false;
  const parts=[];
  for(let i=8;i<bytes.length;){
    const len=bytes.readUInt32BE(i),tag=bytes.toString("ascii",i+4,i+8);
    assert.equal(crc32(bytes.subarray(i+4,i+8+len)),bytes.readUInt32BE(i+8+len));
    if(tag==="IHDR"){
      w=bytes.readUInt32BE(i+8);h=bytes.readUInt32BE(i+12);
      assert.equal(bytes[i+16],8);assert.equal(bytes[i+17],2);
    }
    if(tag==="IDAT")parts.push(bytes.subarray(i+8,i+8+len));
    if(tag==="IEND")end=true;
    i+=12+len;
  }
  assert(end);
  const inflated=inflateSync(Buffer.concat(parts));
  assert.equal(inflated.length,(1+w*3)*h);
  const rgb=Buffer.alloc(w*h*3);
  for(let y=0;y<h;y++){
    const at=y*(1+w*3);
    assert.equal(inflated[at],0);
    inflated.copy(rgb,y*w*3,at+1,at+1+w*3);
  }
  return rgb;
}
const bounds=[-3,4,-4,3],rgba=new Uint8ClampedArray(64*64*4);
for(let y=0;y<64;y++)for(let x=0;x<64;x++)rgba.set([x,y,97,255],(y*64+x)*4);
const source={bounds,rgba,pins:[["border","id",0,0],["corner","id",4096,0]],grid:true};
async function render(plan,src){
  const result=Buffer.alloc(plan.width*plan.height*3);
  for(const tile of mapTiles(plan,"test")){
    const bytes=await tilePng(tile,plan,src,new AbortController().signal);
    const rgb=png(Buffer.from(await bytes.arrayBuffer()));
    assert.equal(rgb.length,tile.imageW*tile.imageH*3);
    const x=(tile.gridX0-plan.manifest.gridX0)*plan.manifest.pixelsPerCell;
    const y=(plan.manifest.gridY1-tile.gridY1)*plan.manifest.pixelsPerCell;
    for(let row=0;row<tile.imageH;row++)rgb.copy(result,((row+y)*plan.width+x)*3,row*tile.imageW*3,(row+1)*tile.imageW*3);
  }
  return result;
}
const full=gridPlan(bounds,2,64,false);
const north=await render(full,{bounds,rgba,pins:[],grid:false});
assert.deepEqual([...north.subarray(0,3)],[0,0,97]);
assert.deepEqual([...north.subarray(-3)],[63,63,97]);
for(const p of [4,7,8,17,33]){
  const one=await render(gridPlan(bounds,2,p*8,false),source);
  const many=await render(gridPlan(bounds,2,p*8,true,p*3),source);
  assert(one.equals(many),"Tile seam or flipped cells at "+p+" px/cell");
}
const abort=new AbortController();abort.abort();
await assert.rejects(tilePng(entries[0],texture,source,abort.signal),{name:"AbortError"});
if(process.argv[2]){
  const catalog=JSON.parse(await readFile(resolve(process.argv[2],"demo/models/bethesda-world/catalog.json")));
  let count=0;
  for(const w of catalog.worlds){
    const extent=exteriorBounds(catalog.cells.filter(c=>c[6]===w.id));
    if(w.id===catalog.main){assert.deepEqual(extent,grid);assert.deepEqual(w.bounds,land)}
    for(const bounds of [extent,w.bounds].filter(Boolean))for(let layer=0;layer<5;layer++){
      for(const scale of [.25,.5,1,2,4])for(const tiled of [true,false]){
        const initial=gridPlan(bounds,layer,4096,tiled);
        const plan=gridPlan(bounds,layer,scaleEdge(initial,scale),tiled,2048);
        let pixels=0;
        for(const t of mapTiles(plan,"review")){
          assert(Math.max(t.imageW,t.imageH)<=(tiled?2048:16384));pixels+=t.imageW*t.imageH;
        }
        assert.equal(pixels,plan.width*plan.height);count++;
      }
    }
  }
  console.log(count,"plans verified across",catalog.worlds.length,"worldspaces.");
}
console.log("Verified resolution, grid extents, north orientation, tile seams, marker edges, PNG checksums and cancellation.");
