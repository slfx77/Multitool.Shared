// SPDX-License-Identifier: 0BSD
// node collect-travels-maps.mjs <TRAVELS-3D> <private demo/models/travels-maps>
import {readFileSync,writeFileSync,readdirSync,mkdirSync} from "node:fs";
import {join} from "node:path";
import assert from "node:assert/strict";
import {createHash} from "node:crypto";

const [, ,base,out]=process.argv;
mkdirSync(out,{recursive:true});
const bytes=path=>readFileSync(join(base,path));
const text=path=>bytes(path).toString("utf8").replaceAll("\r","");
const sha=data=>createHash("sha256").update(data).digest("hex");
const references="d20/sr2/captures-b066/";
const towns=Array.from(text("spec/S4-town.md").matchAll(/^ *\d{1,2} +([.#A-Z]{19}) *$/gm),match=>match[1]);
assert.equal(towns.length,38);
function snapshot(path,name,game,map,lens,yaw){
  const data=bytes(path);
  const receipt=JSON.parse(text(path+".capture.json"));
  assert.equal(receipt.output.pngSha256.toLowerCase(),sha(data));
  assert.equal(receipt.profile,game);
  assert.equal(receipt.entry.id,"travels/dungeon/"+map);
  assert.equal(receipt.camera.explicitPose.yawDegrees,yaw);
  assert.equal(receipt.request.gameLens??0,lens);
  assert.equal(receipt.output.width*156,receipt.output.height*176);
  writeFileSync(join(out,name),data);
  return name;
}
const delta=[[0,-1],[1,0],[0,1],[-1,0]];
const catalog=[];
for(const id of ["stormhold","dawnstar"]){
  const sh=id==="stormhold";
  const name=sh?"Stormhold":"Dawnstar";
  const glb="d15/run-053/glb-"+name+"/The Elder Scrolls Travels - "+name+" (J2ME - Final)/travels/dungeon/";
  const wallRows=text("mirror/out-"+id+".txt").split("\n");
  const maps=[];
  for(let number=1;number<=37;number++){
    const b=bytes(glb+number+".glb");
    assert.equal(b.toString("ascii",0,4),"glTF");
    const doc=JSON.parse(b.subarray(20,20+b.readUInt32LE(12)));
    const label=doc.nodes[0].name;
    const markers=doc.nodes.flatMap(node=>{
      const match=/^(.+) at \((\d+), (\d+)\)$/.exec(node.name);
      if(!match)return [];
      const [,title,x,y]=match;
      return [{title,x:+x,y:+y,kind:title.startsWith("chest ")?"Chest":title.includes("monster type")?"Monster":"Person"}];
    });
    const i=wallRows.findIndex(row=>row.startsWith("id="+number+" "));
    const hub=number===1;
    assert(hub||i>=0);
    const rows=hub?towns.slice(sh?19:0,sh?38:19):wallRows.slice(i+1,i+36);
    for(const row of rows)assert.equal(row.length,hub?19:35);
    const doors=hub?[1,2,3,4]:Array.from(wallRows[i].matchAll(/door[12]=(\d)/g),m=>+m[1]);
    const previous=(number-2)%9===0?maps[0]:maps.at(-1);
    const [dx,dy]=hub?[0,0]:delta[doors.at(-1)-1];
    const col=hub?0:previous.col-dx,row=hub?0:previous.row-dy;
    for(const marker of markers)assert.notEqual(rows[marker.y][marker.x],"#",name+" "+label);
    maps.push({number,label,col,row,doors,rows,markers});
  }
  assert.equal(new Set(maps.map(m=>m.col+","+m.row)).size,37);
  let passages=0,closed=0;
  for(const m of maps){
    m.neighbors=delta.map(([dx,dy],i)=>{
      const n=maps.find(n=>m.col+dx===n.col&&m.row+dy===n.row);
      const open=m.doors.includes(i+1);
      if(!n){assert(!open);return 0}
      assert.equal(open,n.doors.includes((i+2)%4+1));
      if(open)passages++;else closed++;
      return open?n.number:-n.number;
    });
  }
  assert.equal(passages,72);assert.equal(closed,8);
  const frames=[];
  for(const file of readdirSync(join(base,references+"canonical")).sort()){
    const match=/^c(\d+)-(\w+)-(town|camp|map2)-(\d+)-(\d+)-([nesw])-lens1.png$/.exec(file);
    if(!match||match[2]!==id)continue;
    const map=match[3]==="map2"?2:1,x=+match[4],y=+match[5],facing="nesw".indexOf(match[6]);
    const key="v"+match[1];
    const shot="view_"+[map,x,y,facing+1].join("_")+".png";
    const ref=bytes("emulator/compare-"+(sh?"sh-002":map===2&&y===34?"ds-003":"ds-002")+"/"+shot);
    assert.equal(ref.readUInt32BE(16),176);assert.equal(ref.readUInt32BE(20),156);
    const art=key+"-art.png";
    writeFileSync(join(out,art),ref);
    const scene=snapshot(references+"canonical/"+file,key+"-scene.png",name,map,1,facing*90);
    const alt=map===2&&y>=31?snapshot("d17/captures/walk-lens-off/"+id+"-walk-"+String((34-y)*3).padStart(2,"0")+".png",key+"-normal.png",name,map,0,0):"";
    assert.notEqual(maps[map-1].rows[y][x],"#");
    frames.push({map,x,y,facing,art,scene,alt,yaw:0});
  }
  const start=frames.find(f=>f.map===2&&f.y===34);
  assert.equal(frames.length,sh?21:20);
  for(const yaw of [3,8,15,30]){
    const shot=lens=>snapshot(references+"turn-"+(sh?"":"dawnstar-")+"lens-"+(lens?"on":"off")+"/t-"+id+"-yaw"+String(yaw).padStart(2,"0")+"-lens"+lens+".png",id+"-"+yaw+"-"+lens+".png",name,2,lens,yaw);
    frames.push({...start,scene:shot(1),alt:shot(0),yaw});
  }
  catalog.push({id,name,maps,frames});
  console.log(name,maps.length,"maps",passages/2,"passages",closed/2,"unopened links",frames.length,"perspectives");
}
writeFileSync(join(out,"catalog.json"),JSON.stringify(catalog)+"\n");
