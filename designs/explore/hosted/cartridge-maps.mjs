// SPDX-License-Identifier: 0BSD
import {createHash} from "node:crypto";
import assert from "node:assert/strict";

// Only the reviewed indexes and packed PNGs belong in the private demo.
// Each map state can share a collision image with other states.
const catalogs=[
  ["gbc",[5,7,9],120,"c27ad0b1c729f5923218bd5484418f3401835d3540db06a80c237765cc412dda"],
  ["gba",[9],27,"89df3b27b340f674a84d2eb46217c53a354315feb690afe0f4521d15f9115b68"]
];
const digest=data=>createHash("sha256").update(data).digest("hex");
export function stageCartridgeMaps(read,emit){
  for(const [platform,counts,views,hash] of catalogs){
    const path="demo/models/neversoft-"+platform+"/";
    const index=read(path+"index.json"),images=read(path+"maps.bin");
    const catalog=JSON.parse(index);
    assert.equal(catalog.sha256,hash);
    assert.equal(digest(images),hash);
    assert.deepEqual(catalog.games.map(g=>g.levels.length),counts);
    const layers=platform==="gba"?["art","collision","overlay"]:["art","collision"];
    const ranges=new Map();
    let total=0;
    for(const game of catalog.games){
      const names=new Set();
      for(const level of game.levels){
        assert(level.states.length);
        for(const state of level.states){
          assert(/^[\w-]+$/.test(state.stem)&&!names.has(state.stem),state.stem);
          names.add(state.stem);
          for(const layer of layers){
            const {start,length,width,height,sha256}=state[layer];
            const png=images.subarray(start,start+length);
            assert.equal(png.length,length);
            assert.equal(png.toString("hex",0,8),"89504e470d0a1a0a");
            assert.equal(png.readUInt32BE(16),width);
            assert.equal(png.readUInt32BE(20),height);
            assert.equal(digest(png),sha256);
            if(ranges.has(start))assert.equal(ranges.get(start),length);
            ranges.set(start,length);
            total++;
          }
        }
      }
    }
    let end=0;
    for(const [start,size] of [...ranges].sort(([a],[b])=>a-b)){
      assert.equal(start,end);
      end+=size;
    }
    assert.equal(end,images.length);
    assert.equal(total,views);
    emit(path+"index.json",index);
    emit(path+"maps.bin",images);
  }
}
