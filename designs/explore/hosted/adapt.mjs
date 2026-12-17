// SPDX-License-Identifier: 0BSD
// Only transform the staged Site. The local, full-media demo stays intact.
export function adapt(file, text) {
  let src = text.replaceAll("\r\n","\n");
  function swap(from,to) {
    if (!src.includes(from)) throw Error(file+" missing "+from);
    src = src.replace(from, () => to);
  }
  function span(start, end, next) {
    const a = src.indexOf(start), b = end ? src.indexOf(end, a + start.length) : src.length;
    if (a < 0 || b < 0) throw Error(file+" missing "+start+" or "+end);
    src = src.slice(0,a) + next + src.slice(b);
  }
  const transport = 'import {timeline} from "./timeline.js";\n';
  switch (file) {
    case "demo/index.html":
      span("<footer>", "</footer>", '<footer><a data-review href="/">Screen review</a><a data-feedback href="/">Feedback</a>');
      swap('<button id="shortcut-help"', '<a data-review href="/">Screens</a><a data-feedback href="/">Feedback</a><button id="shortcut-help"');
      swap('</body>', '<script type="module" src="./review-links.js"></script></body>');
      break;
    case "demo/workspace.css":
      src += `
.application-bar a {color:var(--accent,#73d5ff);font-size:13px;white-space:nowrap;text-decoration:none}
.application-bar a:hover {text-decoration:underline}
.application-bar [data-review] {margin-left:auto}
.application-bar #shortcut-help {margin-left:0}
@media (max-width:520px) {
 .application-bar {padding:6px 8px;flex-wrap:wrap}
 .application-bar select {flex:1 1 130px}
}
`;
      break;
    case "demo/awe-media.js":
      src='import {drawPeaks,soundTools} from "./timeline.js";\nimport {audioPeaks} from "./awe-peaks.js";\n'+src;
      swap("const previewExports=false;", "const previewExports=true;");
      span("function soundTools(", "export function showMedia(", "");
      span("exportMedia(row,\"original\",lifetime.signal)","button.ondblclick=()=>play?.();","drawPeaks(canvas,audioPeaks[row.file]);\n      ");
      swap("play=soundTools(preview,row,state,local.signal);","play=soundTools(preview,row,state,local.signal,audioPeaks[row.file]);");
      break;
    case "demo/awe-media-data.js":
      swap("const {sources,bytes}=await openPack", "const {sources}=await openPack");
      swap(",bytes:bytes.subarray(row.start,row.start+row.length)", "");
      span("  if(row.recovered){","  const bytes = await getBytes(row.image,signal);",'  if(row.kind==="sounds")throw Error("Export recordings in the desktop app.");\n');
      break;
    case "demo/awe-scripts.js":
      src=transport+src;
      span('  const player = h("audio");','  return section;', '  timeline(section,audio.durationSeconds||3,{signal});\n');
      break;
    case "demo/awe-recovered-preview.js":
      src='import {timeline,drawStrip} from "./timeline.js";\n'+src;
      swap("waveform(row,bytes,canvas);","drawStrip(canvas,row.frames/row.rate);");
      span('    const player=h("audio"),wave=', '  const img=h("img"),frame=', '    return timeline(host,row.frames/row.rate).pause;\n  }\n');
      break;
    case "demo/awe-recovery.js":
      swap("function save(batch){", 'function save(batch){\n    if(batch.some(row=>row.kind==="Wave")){message.textContent="Use the desktop app to export a selection with sound.";return}');
      break;
    case "demo/bethesda-dialogue.js":
      src=transport+src;
      span("function voicePreview(source)", "function showLines(", 'function voicePreview(){const div=h("div");div.transport=timeline(div,3);div.className="voice-timing";return div}\n\n');
      swap('right.querySelector("audio")?.play()', 'right.querySelector(".voice-timing")?.transport.play()');
      break;
    case "demo/record-browser.js":
      src=transport+src;
      span('if(lastAudio?.dataset.ref===ref','          },"record-play");',`if(lastAudio?.ref===ref && !lastAudio.paused) {lastAudio.pause();return;}
            lastAudio?.pause();
            const strip=h("div");
            item.querySelector(".sound-preview")?.remove();
            strip.className="sound-preview";item.append(strip);
            lastAudio=timeline(strip,3,{noStrip:true,play:true});lastAudio.ref=ref;
`);
      swap('const player=h("audio");player.controls=true;player.preload="none";','const holder=h("div");');
      span("const update=()=>{player.pause();player.src=new URL(doc.audio","    }\n    right.append(...edgeGroups(ref))",`const update=()=>{lastAudio?.pause();holder.replaceChildren();lastAudio=timeline(holder,3);};
      select.onchange=update;update();right.append(select,holder);
`);
      break;
    case "demo/oregon-recordings.js":
      src='import {visualRecording} from "./timeline.js";\n'+src;
      span("let recent;",null,`export async function recording(){throw Error("Export recordings in the desktop app.")}
export function showRecording(row,host,contents,play){
  return visualRecording(row,host,contents,play,drawPeaks(row));
}
`);
      break;
    case "demo/oregon-assets.js":
      src=transport+src;
      swap('else if(r.kind==="EmbeddedWav"){s.inspect="Preview";select(r);preview.querySelector("audio")?.play().catch(()=>{})}', 'else if(r.kind==="EmbeddedWav"){s.inspect="Preview";select(r,true)}');
      swap("const bytes=original(model,r);",`if(r.kind==="EmbeddedWav"||isMidi(r)&&s.inspect==="Contents"){
      if(s.inspect==="Contents")preview.append(note("Original media is available in the desktop app."));
      else stopMidi=timeline(preview,3,{play:playNow}).pause;
      return;
    }
    const bytes=isMidi(r)?null:original(model,r);`);
      span('}else if(r.kind==="EmbeddedWav"){\n      const audio=', '}else if(r.kind==="StringTable")','');
      swap("r.notes.length.toLocaleString()", "r.noteCount.toLocaleString()");
      break;
    case "demo/oregon-asset-data.js":
      swap("export function original(model,r){",'export function original(model,r){\n  if(["EmbeddedWav","LooseMid","LooseWav"].includes(r.kind))throw Error("Use the desktop app for original media.");');
      break;
    case "demo/catalog-inspector.js":
      swap("export const resourceBytes = (row) => ", 'export const resourceBytes = (row) => {if(row.previewOnly)throw Error("Use the desktop app for original media.");return ');
      swap("ch.charCodeAt(0));","ch.charCodeAt(0));};");
      swap("  inspectBytes(host, resourceBytes(row),", '  if(row.previewOnly)host.append(note("Original media is available in the desktop app."));\n  else inspectBytes(host, resourceBytes(row),');
      break;
    case "boards/assets/inspect.js":
      src='import {timeline} from "../../demo/timeline.js";\n'+src;
      span('<video id="pixel"', '</video>`', '<img id="pixel" src="${a.thumb}" alt="Video poster">');
      swap('</video>`','`');
      span('  if (a.kind === "Video") {\n    player =', "function hexUI",`  if (a.kind === "Video") {
    const controls = id("videoPlay").parentElement;
    controls.replaceChildren();
    player = timeline(controls,4,{noStrip:true});
    img.ondblclick=playSelected;
  }
}
`);
      span('<video controls playsinline', '</video>', '<img src="${esc(picked[0].thumb)}" alt="Clip poster" style="width:100%"><div id="clip-transport"></div>');
      swap('</video>','');
      swap('player = id("clip-range").querySelector("video");','player = timeline(id("clip-transport"),4,{noStrip:true});');
      span('<audio class="audioctl"', '</audio>`', '<div id="silent"></div>');
      swap('</audio>`','`');
      span('  if (a.kind === "Audio") {\n    player = box',null,'  if(a.kind==="Audio")player=timeline(id("silent"),3,{noStrip:true});\n}\n');
      break;
  }
  return src;
}
