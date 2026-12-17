// Node smoke test for the standalone concept board. Uses a small DOM stub, no browser, CLI or network.
const assert = require("node:assert/strict");
const fs = require("node:fs");
const vm = require("node:vm");
const path = require("node:path");
const html = fs.readFileSync(path.join(__dirname,"public/cli-concepts.html"),"utf8");
const source = html.match(/<script>([\s\S]*?)<\/script>/)[1];
const catalog = html.match(/<script type="text\/plain" id="catalog">([\s\S]*?)<\/script>/)[1];
const storage = new Map();
function session(hosted=false, offline=false, blocked=false){
  const nodes = new Map(), requests=[], files=[];
  class Element {
    constructor(id){
      this.id=id;
      this.value="";
      this.textContent="";
      this.children=[];
      this.classList={remove(){},toggle(){}};
      this.dataset={};
      this.style={removeProperty(){}};
      nodes.set(id,this);
    }
    set innerHTML(s){
      this.markup=s;
      this.children=[];
      for(const m of s.matchAll(/<(input|select|button|textarea) id="([^"]+)"([^>]*)>/g)){
        const el=new Element(m[2]);
        if(m[1]==="select")el.value=s.slice(m.index).match(/<option>([^<]*)/)[1];
        if(m[1]==="textarea")el.value=s.slice(m.index+m[0].length).split("</textarea>")[0];
        if(m[1]==="input")el.value=m[3].match(/value="([^"]*)"/)[1];
      }
      for(const m of s.matchAll(/data-row="(\d+)"[^>]*>/g))this.children.push({dataset:{row:m[1]},checked:m[0].includes(" checked"),disabled:m[0].includes(" disabled")});
    }
    get innerHTML(){return this.markup}
    querySelector(){return null}
    querySelectorAll(q){return q==="input:checked"?this.children.filter(x=>x.checked):[]}
    addEventListener(){}
    showModal(){this.open=true}
    close(){this.open=false}
    focus(){}
    click(){files.push(this.download)}
  }
  for(const m of html.split('<script type="text/plain"')[0].matchAll(/ id="([^"]+)"/g))new Element(m[1]);
  new Element("catalog").textContent=catalog;
  const $=id=>{assert(nodes.has(id),id);return nodes.get(id)};
  const location={hash:"",origin:hosted?"https://multitool-design-review.mmc997.chatgpt.site":"null"};
  const sandbox={
    document:{getElementById:$,querySelectorAll:()=>[],body:new Element("body"),createElement:()=>new Element("link")},
    localStorage:{getItem(k){if(blocked)throw Error();return storage.get(k)},setItem(k,v){if(blocked)throw Error();storage.set(k,v)}},
    window:{addEventListener(){}},location,URL,Blob,AbortSignal,setTimeout:fn=>fn(),
    async fetch(url,options){
      assert.equal(url,"/api/feedback");
      requests.push(options);
      if(offline)throw Error();
      return {ok:true,json:async()=>options.method?{id:"example",...JSON.parse(options.body),at:new Date().toISOString()}:{notes:[]}};
    }
  };
  vm.runInNewContext(source+"\nglobalThis.board={groups,route,openRoute,inputs,getRows:()=>displayed,getNotes:()=>notes};",sandbox);
  const board=sandbox.board;
  const go=fragment=>{location.hash=fragment;board.openRoute()};
  const change=(key,v)=>{
    const n=Object.keys(board.inputs()).indexOf(key);
    assert(n!==-1,key);
    const el=$("setting"+n);
    el.value=v;
    el.oninput();
    assert($("example").hidden);
  };
  return {$,board,requests,files,go,change,location};
}
async function check(){
  const {$,board,requests,files,go,change,location}=session();
  assert.equal(board.groups.length,17);
  assert.deepEqual([...new Set(board.groups.map(g=>g.app))].map(a=>board.groups.filter(g=>g.app===a).length),[8,6,2,1]);
  const routes=new Set();
  for(const g of board.groups){
    assert($("coverageList").innerHTML.includes(board.route(g)));
    assert(g.context&&g.error&&g.path);
    for(const a of g.actions){
      const key=board.route(g,a);
      assert(!routes.has(key));
      routes.add(key);
      assert(a.head.length>=3&&a.rows.length>0&&a.output&&a.command&&a.fields.length,key);
      for(const row of a.rows)assert.equal(row.length,a.head.length,key);
      go(key);
      assert.equal($("title").textContent,a.title);
      assert.equal($("example").hidden,false,key+" "+$("message").textContent);
      assert($("graphic").innerHTML.includes("<svg"));
      assert(!/NaN|undefined/.test($("graphic").innerHTML),key);
      assert($("data").innerHTML.includes("<table>"));
      $("issue").onclick();
      assert($("example").hidden);
      assert($("message").textContent.length>20,key);
      $("issue").onclick();
      assert(!$("example").hidden);
      $("download").onclick();
      assert(files.at(-1).endsWith(".json"));
    }
  }
  assert.equal(routes.size,128);
  console.log(board.groups.length+" groups, "+routes.size+" distinct examples with inputs, result tables, issue states and JSON downloads");
  go("#scripts/rename-chks");
  assert($("graphic").innerHTML.includes(">standardkeyq.bin.ps3</text>"),"Rename diagram must retain the PS3 extension");
  assert.equal($("data").children.filter(c=>c.disabled).length,2);
  $("data").children[0].checked=false;
  $("data").onchange();
  $("confirm").onclick();
  assert($("review").open);
  assert($("reviewPlan").innerHTML.includes("cas.pak.ps3"));
  assert(!/standardkeyq\.bin\.ps3|dbg\.pak\.ps3|Unknown/.test($("reviewPlan").innerHTML));
  $("apply").onclick();
  assert(!$("review").open&&$("confirm").disabled);
  go("#archives/validate");
  $("source").value="example.BA2";
  $("source").oninput();
  $("preview").onclick();
  assert($("example").hidden&&$("message").textContent.includes("BA2"));
  $("reset").onclick();
  assert(!$("example").hidden);
  go("#media/frame-selection");
  change("Every","0");
  $("preview").onclick();
  assert($("example").hidden);
  change("Every","24");
  $("preview").onclick();
  assert.equal(board.getRows().length,3);
  go("#mobile/resource-graph");
  change("Resolve","No");
  $("preview").onclick();
  assert($("example").hidden);
  change("Language code","");
  $("preview").onclick();
  assert(!$("example").hidden);
  go("#replay/replay-view");
  assert(!("Yaw" in board.inputs()));
  go("#conversion/archive-report");
  change("Writer","OBJ");
  change("Overwrite","Yes");
  $("preview").onclick();
  assert($("data").innerHTML.includes(".obj")&&!$("confirm").hidden);
  go("#catalog/catalog-listing");
  $("data").children[1].checked=false;
  $("data").onchange();
  $("toExtract").onclick();
  go(location.hash);
  assert.equal(board.getRows().length,2);
  go("#catalog/convert-selection");
  assert.equal(board.getRows().length,2);
  assert($("data").innerHTML.includes("Extract original"));
  change("Exact IDs","MAP:01");
  $("preview").onclick();
  assert($("example").hidden);
  change("Exact IDs","map:01\nmap:01");
  $("preview").onclick();
  assert.equal(board.getRows().length,1);
  go("#catalog/extract-originals");
  assert.equal(board.getRows().length,1);
  console.log("Verified rename subset, BA2 guard, frame intervals, graph dependency, replay, conversion report and exact ID reuse");
  await $("feedback").onclick();
  $("note").value="A note <script> & details";
  await $("save").onclick();
  assert($("notes").innerHTML.includes("&lt;script&gt;"));
  assert.equal(requests.length,0);
  $("exportNotes").onclick();
  assert.equal(files.at(-1),"multitool-concept-feedback.json");
  assert.equal(session().board.getNotes().length,1);
  for(const [hosted,offline,blocked,expected] of [[false,true,true,"blocks storage"],[true,true,false,"did not confirm"],[true,false,false,"Saved to the private"]]){
    const s=session(hosted,offline,blocked);
    await s.$("feedback").onclick();
    s.$("note").value="Second note";
    await s.$("save").onclick();
    assert(s.$("feedbackState").textContent.includes(expected));
    assert.equal(s.requests.length,hosted?2:0);
    if(hosted)assert.equal(JSON.parse(s.requests[1].body).update,"20261212-cli-concepts");
  }
  console.log("Local notes, reload, export, unavailable storage, simulated site responses and failure fallback passed. No live requests.");
}
check().catch(e=>{console.error(e);process.exitCode=1});
