// SPDX-License-Identifier: 0BSD
// Private, fixed review inputs only. See README for provenance. No original archive, models or scripts are emitted.
import {readFileSync,writeFileSync,readdirSync,mkdirSync} from "node:fs";
import {inflateSync} from "node:zlib";
import {join} from "node:path";
import {createHash} from "node:crypto";
import assert from "node:assert/strict";
const [base,out]=process.argv.slice(2);
mkdirSync(out,{recursive:true});
const read=name=>readFileSync(join(base,name));
const write=(name,data)=>writeFileSync(join(out,name),data);
const str=b=>b.toString("latin1").split("\0")[0];
const n=(b,i)=>b.readUInt32LE(i);
const round=x=>Math.round(x*100)/100;

// Match the two WorldLegend palettes (OKLCH .72, .22).
function swatch(deg){
  const a=.22*Math.cos(deg*Math.PI/180), b=.22*Math.sin(deg*Math.PI/180);
  const l=(.72+.3963377774*a+.2158037573*b)**3;
  const m=(.72-.1055613458*a-.0638541728*b)**3;
  const s=(.72-.0894841775*a-1.291485548*b)**3;
  const hex=c=>Math.round(255*Math.min(1,Math.max(0,c<=.0031308?12.92*c:1.055*c**(1/2.4)-.055))).toString(16).padStart(2,"0");
  return "#"+hex(4.0767416621*l-3.3077115913*m+.2309699292*s)+
    hex(-1.2684380046*l+2.6097574011*m-.3413193965*s)+hex(-.0041960863*l-.7034186147*m+1.707614701*s);
}
const legend=rows=>rows.map(([label,hue,on=true])=>({label,color:swatch(hue),on}));
const sk={id:"shadowkey",layers:legend([
  ["Trigger zones",85],["Path points",320],["Monsters and NPCs",25],["Merchants",145],["Doors",250],
  ["Trapped doors and chests",0],["Loot containers",60],["Traps",345],["Items",200],["Static props",170,false],
  ["Other kinds",285],["Unresolved placements",110],["Player start",225],["Arrivals",300],["Level effects",42]
]),zones:[]};
const psp={id:"psp",layers:legend([
  ["Entrances",145],["Exits",25],["Patrol points",250],["Spawners",0],["Containers",60],["Doors",200],
  ["Scene objects",320],["Sky and fog",285,false],["Trigger volumes and nodes",85],["Lights",100,false],["Other entities",170,false]
]),zones:[]};
const classes=["CPlayerSpawner","ZoneTrigger","CPatrolPoint","CLootableSpawner CGenericSpawner","CContainerBehaviour","CDoor",
  "CSceneObject CStaticObject CSolidObject CSmashableObject CRotator CPathFollower","CSkyDome CFogEffect CFogEffectGround",
  "AreaTriggerBox CRuleTrigger CScreenShakeTrigger DataTrigger CTeleportNode CMoverNode","CColorLight CFastLightSource"];
const point=(name,layer,x,y,position,target="",entrance="",width=0,height=0)=>({name,layer,x,y,position,target,entrance,width,height});
function shadowPoints(ent,id,height){
  const table=new Map(read("entities.txt").toString("latin1").split(/\r?\n/).filter(x=>/^\s*\d/.test(x)).map(line=>{
    const [id,,kind,name]=line.trim().split(/\s+/);
    return [Number(id),{kind:Number(kind),name:name.replace(/^!/,"")}];
  }));
  const points=[];
  for(let i=0;i<n(ent,0);i++){
    const r=ent.subarray(4+i*72),id=n(r,28),def=table.get(id);
    const layer=id===1?12:!def?11:([10,9,2,8,8,8,8,3,6,8,7,4,5,10,8,8,8][def.kind]??10);
    const [x,y,z]=[0,4,8].map(p=>r.readInt32LE(p)/256);
    const label=layer===12?"Player start":str(r.subarray(32,40))||def?.name||"Unknown placement";
    points.push(point(label+" · "+id,layer,x,height-y,"Tiles "+[x,y,z].map(round).join(", ")));
  }
  const starts=points.filter(p=>p.layer===12);
  for(const [i,m] of starts.entries()){
    m.disabled=i!==starts.length-1;
    m.name=m.disabled?"Player start (superseded)":"Player start";
  }
  const zon=read(id+".zon");
  for(let i=0;i<zon.readUInt16LE(0);i++){
    const r=zon.subarray(2+i*72),[x,y,u,v]=[0,2,4,6].map(j=>r.readUInt16LE(j));
    points.push(point(str(r.subarray(8,72))||"Trigger "+i,0,(x+u)/2,(y+v)/2,"Tiles "+x+", "+(height-v)+" – "+(u-1)+", "+(height-1-y),"","",u-x,v-y));
  }
  const paths=read(id+".pth");
  let pos=2;
  for(let i=0;i<paths.readUInt16LE(0);i++){
    const name=str(paths.subarray(pos,pos+64)),count=paths.readUInt16LE(pos+64);
    pos+=68;
    for(let j=0;j<count;j++,pos+=8){
      const x=n(paths,pos)/256,y=n(paths,pos+4)/256;
      const marker=point(name+" "+j,1,x,height-y,"Tiles "+[x,y].map(round).join(", "));
      if(!j)marker.pathStart=true;
      points.push(marker);
    }
  }
  assert.equal(pos,paths.length);
  return points;
}
function readEntity(b,i){
  let kind="",section="",pos=null,target="",entrance="";
  for(let p=4;n(b,p)!==0;p+=n(b,p)){
    assert(n(b,p)>=8&&p+n(b,p)<=b.length);
    const word=n(b,p+4),data=b.subarray(p+8,p+n(b,p));
    if(word===0x20000000)kind=str(data);
    else if(word===0x80000000)section=str(data);
    else if(section==="CSystemCommands"&&word===1){
      assert.equal(data.length,64);
      pos=[48,52,56].map(p=>data.readFloatLE(p));
    }else if(section==="ZoneTrigger"&&word===0)target=str(data);
    else if(section==="ZoneTrigger"&&word===1||kind==="CPlayerSpawner"&&section==="CBaseBehaviour"&&word===0&&!entrance)entrance=str(data);
  }
  if(!pos)return;
  let layer=classes.findIndex(s=>s.split(" ").includes(kind));
  if(layer===-1)layer=10;
  return point(kind+" · "+i,layer,pos[0],pos[2],"XYZ "+pos.map(round).join(", "),target,entrance);
}
// Additional zones use the available 2D data. Keep the coordinate frame square
// and include the outlying markers when fitting each plot.
function layout(zone,points,grid){
  const w=grid?.readUInt16LE(128),h=grid?.readUInt16LE(130);
  const xs=points.map(p=>p.x),ys=points.map(p=>p.y);
  if(grid){xs.push(0,w);ys.push(0,h);assert.equal(grid.length,132+6*w*h)}
  assert(xs.length);
  const left=Math.min(...xs),top=Math.min(...ys),right=Math.max(...xs),bottom=Math.max(...ys);
  const scale=488/Math.max(right-left,bottom-top,1),cx=(left+right)/2,cy=(top+bottom)/2;
  for(const m of points){
    m.x=Math.round(256+(m.x-cx)*scale);m.y=Math.round(256+(m.y-cy)*scale);
    m.width=Math.round(m.width*scale);m.height=Math.round(m.height*scale);
  }
  zone.points=points;
  if(grid){
    const cells=Buffer.alloc(256*256);
    for(let y=0;y<256;y++)for(let x=0;x<256;x++){
      const col=Math.floor(cx+(x*2-255)/scale),row=h-1-Math.floor(cy+(y*2-255)/scale);
      if(col<0||col>=w||row<0||row>=h)continue;
      const offset=132+6*(col+w*row);
      cells[x+256*y]=grid[offset]&2?10:73;
    }
    zone.relief=cells.toString("base64");
  }
}
function pspCatalog(){
  const arc=read("GR.ARC");
  assert.equal(arc.length,193893322);
  for(let i=0;i<n(arc,4);i++){
    const p=20+i*16,k=n(arc,12)+n(arc,p),name=str(arc.subarray(k,k+128)),id=name.toLowerCase();
    const b=arc.subarray(n(arc,p+4),n(arc,p+4)+n(arc,p+8));
    psp.files.push({name,length:b.length});
    if(b.length<12||n(b,0)!==0x71c||!b.subarray(12,12+n(b,4)).includes(Buffer.from("CZone\0")))continue;
    const zone={name,id,count:0},points=[];
    let index=0;
    for(let p=0;p<b.length;){
      const kind=n(b,p),end=p+12+n(b,p+4)-(kind===0x1300?8:0);
      assert(end<=b.length&&end>p);
      if(kind===0x704){
        const marker=readEntity(b.subarray(p+12,end),index++);
        if(marker){
          zone.count++;
          points.push(marker);
        }
      }
      p=end;
    }
    psp.zones.push(zone);
    if(id==="rhalta_1"||id==="rhalta_2"){
      console.log(id,zone.count,points.length,points.filter(m=>m.layer<=1).map(m=>[m.name,m.target,m.entrance]));
      attach(zone,points,id==="rhalta_1"?"oblivionpsp-rhalta1-umd":"oblivionpsp-rhalta2");
    }else layout(zone,points);
  }
  assert.equal(psp.zones.length,72);
}
sk.files=JSON.parse(read("shadow-files.json"));
psp.files=[];
for(const path of readdirSync(base).filter(f=>/\.ent$/i.test(f))){
  const ent=read(path),name=path.slice(0,-4),id=name.toLowerCase();
  const zone={name,id,count:n(ent,0)};
  assert.equal(ent.length,4+zone.count*72);
  sk.zones.push(zone);
  const grid=inflateSync(read(id+".zmp").subarray(4));
  const points=shadowPoints(ent,id,grid.readUInt16LE(130));
  if(id==="azra")attach(zone,points,"shadowkey-azra");
  else layout(zone,points,grid);
}
assert.equal(sk.zones.length,21);
pspCatalog();
for(const game of [sk,psp])game.zones.sort((a,b)=>a.name.localeCompare(b.name,"en",{numeric:true}));
assert.deepEqual([sk,psp].map(g=>g.zones.filter(z=>z.scene).length),[1,2]);
for(const g of [sk,psp]){
  const ids=new Set(g.zones.map(z=>z.id));
  for(const f of g.files){
    const key=f.name.toLowerCase();
    const stem=g===sk?key.replace(/\.(zmp|zcp|zsk|ztx|zlu|zfg|ent|sta|sur|zon|pth|stn|pal)$/,""):key.replace(/\.txd$/,"");
    if(ids.has(stem))f.zone=stem;
  }
  g.files.sort((a,b)=>a.name.localeCompare(b.name,"en",{numeric:true}));
  const points=g.zones.flatMap(z=>z.points);
  assert(points.every(p=>p.x>=0&&p.x<512&&p.y>=0&&p.y<512));
  console.log(g.id,g.files.length,g.files.filter(f=>f.zone).length,g.zones.length,points.length,g.zones.reduce((sum,z)=>sum+z.count,0));
}
write("zones.json",JSON.stringify([sk,psp])+"\n");

// Project the actual exported terrain (mesh 0), without textures or placed objects.
// Each cell holds a relief shade. Quantize in the collector so both clients use the same plan.
function attach(zone,points,file){
  const png=read(file+".png"),receipt=JSON.parse(read(file+".png.capture.json").toString().replace(/^\uFEFF/,""));
  assert.equal(receipt.output.pngSha256.toLowerCase(),createHash("sha256").update(png).digest("hex"));
  assert.equal(receipt.entry.label.toLowerCase(),zone.id);
  const raw=read(zone.id+".glb"),len=n(raw,12),g=JSON.parse(raw.subarray(20,20+len));
  const shadow=zone.id==="azra",size=512;
  const groups=g.meshes[0].primitives.filter(p=>!shadow||p.extras.multitoolPrimitiveName.startsWith("floor/"));
  const arrays=groups.map(p=>g.accessors[p.attributes.POSITION]);
  assert(arrays.length);
  const minX=shadow?0:Math.min(...arrays.map(a=>a.min[0]),...points.map(p=>p.x)),maxX=shadow?128:Math.max(...arrays.map(a=>a.max[0]),...points.map(p=>p.x));
  const minY=shadow?0:Math.min(...arrays.map(a=>a.min[2]),...points.map(p=>p.y)),maxY=shadow?128:Math.max(...arrays.map(a=>a.max[2]),...points.map(p=>p.y));
  const span=Math.max(maxX-minX,maxY-minY)*1.035;
  const u=x=>(x-(minX+maxX)/2)/span+.5,v=y=>(y-(minY+maxY)/2)/span+.5;
  const surface=new Float32Array(size*size).fill(-Infinity);
  function input(index){
    const a=g.accessors[index],buf=g.bufferViews[a.bufferView],offset=28+len+(buf.byteOffset||0)+(a.byteOffset||0);
    const Type=({5126:Float32Array,5125:Uint32Array,5123:Uint16Array})[a.componentType];
    assert(Type);
    if(buf.byteStride&&buf.byteStride!==12){
      assert.equal(a.type,"VEC3");
      return Float32Array.from({length:a.count*3},(_,i)=>raw.readFloatLE(offset+Math.floor(i/3)*buf.byteStride+(i%3)*4));
    }
    return new Type(raw.buffer,raw.byteOffset+offset,a.count*(a.type==="VEC3"?3:1));
  }
  function triangle([x,y,z],[x2,y2,z2],[x3,y3,z3]){
    const a=x2-x,b=y2-y,c=x3-x,d=y3-y,det=a*d-b*c;
    if(Math.abs(det)<1e-6)return;
    const l=Math.floor(Math.min(x,x2,x3)),r=Math.ceil(Math.max(x,x2,x3)),t=Math.floor(Math.min(y,y2,y3)),e=Math.ceil(Math.max(y,y2,y3));
    for(let j=t;j<e;j++)for(let i=l;i<r;i++){
      const s=((i+.5-x)*d-(j+.5-y)*c)/det,k=(a*(j+.5-y)-b*(i+.5-x))/det;
      if(s<0||k<0||s+k>1)continue;
      const index=j*size+i;
      surface[index]=Math.max(surface[index],z+s*(z2-z)+k*(z3-z));
    }
  }
  for(const part of groups){
    const src=input(part.attributes.POSITION),idx=input(part.indices),verts=[];
    for(let i=0;i<src.length;i+=3){
      const [x,y,z]=src.subarray(i,i+3);
      verts.push(shadow?[size*u(x/256),size*v(128-y/256),z/256]:[size*u(x),size*v(z),y]);
    }
    for(let i=0;i<idx.length;i+=3)triangle(verts[idx[i]],verts[idx[i+1]],verts[idx[i+2]]);
  }
  const sorted=surface.filter(Number.isFinite).sort(),lo=sorted[Math.floor(.01*sorted.length)],hi=sorted[Math.floor(.99*sorted.length)];
  assert(sorted.length>1000);
  const shades=Buffer.alloc(surface.length);
  surface.forEach((z,i)=>{
    if(!Number.isFinite(z))return;
    const height=Math.max(0,Math.min(1,(z-lo)/Math.max(hi-lo,.01)));
    const slope=(a,b)=>Math.max(-1,Math.min(1,((Number.isFinite(surface[a])?surface[a]:z-1)-(Number.isFinite(surface[b])?surface[b]:z-1))*size/span));
    const relief=slope(i+size,i-size)+slope(i+1,i-1);
    shades[i]=Math.max(8,Math.min(190,Math.round(44+height*76+relief*28)));
  });
  for(const m of points){
    m.x=Math.round(size*u(m.x));m.y=Math.round(size*v(m.y));
    m.width=Math.round(m.width*size/span);m.height=Math.round(m.height*size/span);
  }
  console.log(zone.id,groups.length,sorted.length,points.length,"outside",points.filter(p=>p.x<0||p.x>511||p.y<0||p.y>511).length);
  assert(points.every(m=>m.x>=0&&m.x<size&&m.y>=0&&m.y<size));
  const scene="zone-"+zone.id.replace("_","-")+".png";
  write(scene,png);
  Object.assign(zone,{points,scene,relief:shades.toString("base64")});
}
