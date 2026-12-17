// SPDX-License-Identifier: 0BSD
// Follow references in the prepared catalog only. The originals stay in the media checkout.
import {gzipSync} from "node:zlib";
import assert from "node:assert/strict";

export function stageAweMaps(read,emit){
  for(const group of ["awe-worlds","awe-chapters"]){
    const base="demo/models/"+group+"/";
    const sent=new Set();
    function file(name,pack=false){
      assert(/^[\w.-]+(?:\/[\w.-]+)*$/.test(name)&&!name.includes(".."),name);
      const path=base+name,data=read(path);
      if(name.endsWith(".png"))assert.equal(data.toString("hex",0,8),"89504e470d0a1a0a");
      if(!sent.has(path))emit(pack?path+".gz":path,pack?gzipSync(data):data);
      sent.add(path);
      return data;
    }
    const json=name=>JSON.parse(file(name));
    const catalog=JSON.parse(read(base+"catalog.json")),ids=new Set(catalog.map(w=>w.id));
    const chapters=group==="awe-chapters";
    assert.equal(ids.size,chapters?15:19);
    assert.equal(catalog.length,ids.size);
    let rooms=0,files=0,objects=0,cells=0,marked=0;
    for(const w of catalog){
      const d=w.id+"/";
      if(w.kind==="level"){
        // Boy Genius is the separately staged 3D sample.
        assert.equal(w.id,"level1");
        continue;
      }
      const gridReport=w.kind==="grid";
      if(gridReport)w.packedGrid=true;
      const report=JSON.parse(file(d+w.id+".json",gridReport));
      file(d+w.id+".txt");
      if(w.kind==="scene"){
        rooms++;
        assert.equal(w.source,chapters?"lights":"employee");
        assert(Array.isArray(report.records));
        const scene=json(d+"scene.json");
        const png=file(d+"room.png");
        assert.equal(png.readUInt32BE(16),scene.width);
        assert.equal(png.readUInt32BE(20),scene.height);
        if(scene.background)file(d+"background.png");
        for(const image of [...scene.layers.map(l=>l.image).filter(Boolean),...scene.grids]){
          assert(image.endsWith(".png"));
          file(d+image);
        }
      }else{
        assert.equal(w.kind,"grid");
        assert.equal(w.source,"nightmare");
        files++;
        const grid=json(d+"grid.json"),bytes=file(d+"cells.bin",true);
        assert.equal(bytes.length,512*512);
        assert.equal(grid.marked,w.marked);
        assert.equal(bytes.reduce((n,x)=>n+Number(x!==0),0),w.marked);
        assert.equal(report.objects.length,w.objects);
        objects+=w.objects;
        cells+=w.marked;
        file(d+w.id+".png");
        if(w.marked){file(d+"markers.png");marked++}
      }
    }
    emit(base+"catalog.json",JSON.stringify(catalog)+"\n");
    if(chapters){
      const {chapters:rows}=json("chapters.json");
      assert.equal(rows.length,3);
      const entries=rows.flatMap(c=>c.rows);
      assert.equal(entries.length,21);
      assert.deepEqual(new Set(entries.map(r=>r.world).filter(Boolean)),ids);
      assert.equal(entries.filter(r=>!r.world&&r.state==="Missing scene").length,6);
      for(const c of rows){
        assert(/^reports\/[\w.-]+\.txt$/.test(c.report));
        file(c.report);
      }
      assert.equal(rooms,15);
    }else assert.deepEqual([rooms,files,marked,objects,cells],[2,16,7,5633,39469]);
  }
}
