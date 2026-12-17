// SPDX-License-Identifier: 0BSD
// Node 24+ · node check-hangar-surfaces.mjs <private-site-public-directory>
import assert from "node:assert/strict";
import {createHash} from "node:crypto";
import {readFile} from "node:fs/promises";
import {registerHooks} from "node:module";
import {resolve} from "node:path";
import {pathToFileURL} from "node:url";
import {levelBytes, levelCatalog} from "./public/demo/neversoft-level-data.js";

const media = pathToFileURL(resolve(process.argv[2] || "public") + "/");
const three = new URL("boards/assets/vendor/three.module.min.js",media).href;
registerHooks({resolve(id,context,next) {
    return id==="three" ? {url:three,shortCircuit:true} : next(id,context);
}});
const THREE = await import("three");
const {levelControls} = await import("./public/demo/neversoft-level-scene.js");
const models = new URL("public/demo/models/",import.meta.url).href;
globalThis.fetch = async url => {
    assert.ok(String(url).startsWith(models));
    return new Response(await readFile(new URL("demo/models/"+String(url).slice(models.length),media)));
};
let frame;
globalThis.requestAnimationFrame = callback => {frame=callback; return 1};
globalThis.cancelAnimationFrame = id => {if(id) frame=undefined};

// Read only the original attribute lanes under test. Avoid GPU, texture decoding and DOM rendering.
function surfaces(bytes) {
    const buffer = new DataView(bytes.buffer,bytes.byteOffset,bytes.byteLength);
    const size=buffer.getUint32(12,true);
    const json=JSON.parse(new TextDecoder().decode(bytes.subarray(20,20+size)));
    function attribute(id) {
        const a=json.accessors[id], view=json.bufferViews[a.bufferView];
        const n=Number(a.type.at(-1)),short=a.componentType===5123, width=short?2:4;
        assert.ok(short&&a.normalized || a.componentType===5126);
        const start=28+size+(view.byteOffset||0)+(a.byteOffset||0);
        const data=short?new Uint16Array(n*a.count):new Float32Array(n*a.count);
        for(let i=0;i<a.count;i++) for(let j=0;j<n;j++){
            const offset=start+i*(view.byteStride||n*width)+j*width;
            data[i*n+j]=short?buffer.getUint16(offset,true):buffer.getFloat32(offset,true);
        }
        return new THREE.BufferAttribute(data,n,short);
    }
    const model=new THREE.Group(), colors=[], uvs=[];
    model.userData=json.scenes[json.scene||0].extras;
    for (const mesh of json.meshes) {
        const group=new THREE.Group();
        model.add(group);
        if(!mesh.extras?.neversoftPsxVertexCarriers){group.name="collision_overlay";continue}
        for(const {attributes:a} of mesh.primitives){
            const flags=attribute(a.COLOR_1);
            const count=Array.from({length:flags.count},(_,i)=>flags.getW(i)).filter(Boolean).length;
            if(!count && a.TEXCOORD_3==null) continue;
            const g=new THREE.BufferGeometry(), part=new THREE.Mesh(g);
            part.userData=mesh.extras;
            group.add(part);
            g.setAttribute("color_1",flags);
            g.setAttribute("_psx_color_0",attribute(a._PSX_COLOR_0));
            g.setAttribute("color",attribute(a.COLOR_0));
            if(count) colors.push(g.getAttribute("color"));
            if(a.TEXCOORD_3!=null){
                for(let i=0;i<=3;i++) g.setAttribute("uv"+(i||""),attribute(a["TEXCOORD_"+i]));
                uvs.push(g.getAttribute("uv"));
            }
        }
    }
    return {model, colors, uvs};
}

const {map}=await levelCatalog();
const snap=list=>list.flatMap(a=>Array.from(a.array));
for(const objects of [true,false]) for(const collision of [true,false]){
    const bytes=await levelBytes(objects,collision);
    const key=(objects?"all":"park")+(collision?"-collision":"");
    assert.equal(createHash("sha256").update(bytes).digest("hex"),key==="all"?map.baseSha256:map.variants[key].sha256);
    const {model,colors,uvs}=surfaces(bytes);
    assert.equal(uvs.length,17);
    assert.equal(colors.length,1);
    const original=snap(uvs);
    const {attachPsxSurface}=await import("./public/demo/neversoft-mesh-surface.js");
    const controls=key==="all-collision"?levelControls({model,canvas:Object.assign(new EventTarget(),{setAttribute(){}}),
        controls:new EventTarget(),draw(){}},map,()=>{}):null;
    const animation=controls?.surface??attachPsxSurface(model,()=>{});
    assert.deepEqual(animation.presence,{hasColourPulses:true,hasTextureWibbles:true});
    animation.set(false,false);
    const still=snap(colors);
    for(const [pulse,wobble] of [[true,false],[false,true],[true,true],[false,false]]){
        animation.set(pulse,wobble);
        if(pulse||wobble){frame(0);frame(83.5)}
        const moved=(list,start,width)=>snap(list).filter((v,i,data)=>i%width===0 &&
            data.slice(i,i+width).some((x,j)=>x!==start[i+j])).length;
        assert.equal(moved(colors,still,4),pulse?18:0,key+" pulses");
        assert.equal(moved(uvs,original,2),wobble?68:0,key+" texture vertices");
    }
    assert.equal(frame,undefined);
    animation.set(true,true);
    (controls??animation).dispose();
    assert.equal(frame,undefined);
    console.log(key+" passed all four settings and cleanup");
}
