// SPDX-License-Identifier: 0BSD
// Row order follows the Foundation checklist. The tags describe design follow-up only.
const milestones = ["Preserve and reconcile","Builds and shell","Browsing, media and operations","Native viewers","Domain presentation","Quality and rollout"];
const rows = [
  [1,"Foundation","Program","Baseline and revisions","Keep the accepted baseline and record each app revision, Shared dependency and test result together.",{}],
  [2,"Foundation","Program","Builds and dependencies","Check Windows apps and command lines, plus the Linux command lines, against the same Shared revision.",{}],
  [2,"Adoption","Native","Shell, settings and accessibility","Check keyboard focus, F1, translations, dependency errors and the source picker at 150% scaling. Try full and half screens.",{"21":"Bethesda","32":"Neversoft","48":"AWE","55":"Oregon Trail"}],
  [3,"Adoption","Native","AWE folders and archives","Switch from a folder to an archive with different data. Verify that tabs, voice availability and selection follow the new source.",{"37":"Folder","42":"Archive","44":"Dialogue"}],
  [3,"Neversoft","Design","Audio inside Files","Try separate VAB preview and extraction rates, checked members, MIDI dependencies and N64 cue states in Files. Compare native bank navigation and failed or partial extractions.",{"22":"Files"}],
  [3,"Bethesda","Design","Game support and mobile saves","Inspect older and current saves in Stormhold and Dawnstar. Try missing and unreadable saves. Follow Shadowkey callbacks and PSP replies. Check quest links and unavailable actions in the app.",{"1":"Assets","2":"Overview","3":"Records","5":"Dialogue"}],
  [3,"Adoption","Native","Oregon Trail source and output","Check a single file, a folder and Win95 media. Preserve original bytes, exact selections and reasons for skipped conversions.",{"49":"Resources","50":"Overview","51":"Records"}],
  [3,"Foundation","Design","Browsing and thumbnails","Show loading and failed tiles, keyboard selection and checks across folders. Test Select all with filtered descendants and replacing a source while previews load.",{"1":"Bethesda","22":"Neversoft","36":"AWE","49":"Oregon Trail"}],
  [3,"Foundation","Design","Media and track selection","Distinguish missing streams from loading. Show track names when available, seeking and switching sources. Check sound and sync in the native player.",{"1":"Assets","22":"Files","35":"AWE audio"}],
  [3,"Adoption","Design","Operations and recovery","Show conflicts, cancellation, retry and partial results for mixed batches. Keep memory addresses specific to dump recovery and preserve original bytes. In Reports, check a file, filter it out and export the selection.",{"8":"Reports","10":"Archives","12":"File Carver","17":"DDX","19":"Batch","46":"AWE recovery"}],
  [4,"Foundation","Design","NIF and SpeedTree models","Show missing textures, material choices and embedded or external animation clips. Explain when a clip cannot play.",{"1":"Assets","11":"Model tools"}],
  [4,"Bethesda","Design","Classic and mobile maps","Compare the Stormhold and Dawnstar floor plans. Open a map from Assets. Filter Shadowkey paths and compare a matched PSP entrance with a missing destination. Check live cameras, sky, lighting and save context in the app.",{"9":"Maps"}],
  [4,"Adoption","Design","AWE animated model export","Review GLB, direct Blender, portable ZIP and JSON plans. Check hidden selections and rest poses. Verify real animation binding, unsupported sources and partial conversion reports in the app.",{"33":"Models","40":"Actors"}],
  [4,"Foundation","Native","Scenes, maps and inspection","Check picking, camera, layers and exports. Keep one Bethesda inspector with tinted filters. Compare Neversoft layers and checked map states. Check AWE rooms, chapters and grids alongside the Oregon scrubber at half width.",{"9":"Bethesda","28":"Neversoft","45":"AWE","54":"Oregon Trail"}],
  [4,"Foundation","Native","Actor portraits and assembled models","Keep the portrait in the grid and the assembled model in the preview. Verify creatures, missing parts and unsupported characters. Boone belongs in Actors. Compare AWE class names, artwork paths and checked originals.",{"7":"Bethesda","40":"AWE"}],
  [5,"Adoption","Design","Records, layouts and actor inventory","Try level, seed and inventory links in Actors. Compare load order, equipment changes, cross-tab history and the remaining game-specific layouts with the original apps.",{"3":"Records","4":"Layouts","7":"Actors","26":"Neversoft","52":"Oregon Trail"}],
  [5,"Adoption","Design","Voice matching and export","Try a loose file and an archive, a missing language or a different plugin in New Vegas. Check the speaker, matching evidence and WAV export decision in AWE. The timing preview is silent.",{"5":"Bethesda","39":"AWE folder","44":"AWE archive"}],
  [5,"Adoption","Design","Fallout 3 and New Vegas conversations","Retain choices, conditions, result scripts and the conversation trail. Check face and body movement through pause, seek and line changes.",{"5":"Dialogue","7":"Actors"}],
  [5,"Foundation","Design","Skyrim speech and animation","Show how voice, lip data and companion files match a line. Keep a readable record when audio or animation is absent. Test playback in the app.",{"5":"Dialogue"}],
  [5,"Adoption","Design","Dialogue Views and overrides","Show which plugin supplies each node, unresolved links and override order. Check Skyrim and Fallout 4 examples and hide the tab without view data.",{"6":"Dialogue Views"}],
  [6,"Foundation","Native","Diagnostics and shared controls","Check that a missing dependency leads to useful settings and logs. Verify that shared and app-specific tools present errors consistently.",{"20":"Diagnostics","21":"Preferences","47":"AWE setup"}],
  [6,"Foundation","Program","Documentation and measured costs","Track the dependency graph, documentation and measured startup, memory and rendering costs for the builds under review.",{}],
  [6,"Adoption","Program","Licensing and distribution","Check notices, license texts and provenance against the actual delivered files for each platform.",{}],
  [6,"Foundation","Program","Final readiness","Foundation reconciles the preceding rows and exact platform outputs before release. Dates remain tentative.",{}]
];

const dialog = document.querySelector("#coverage");
const form = dialog.querySelector("form");
const counts = document.createElement("section");
counts.id = "view-counts";
while (form.nextSibling) counts.append(form.nextSibling);
const switcher = document.createElement("nav");
switcher.setAttribute("aria-label", "Coverage");
switcher.className = "coverage-modes";
switcher.innerHTML = '<button aria-controls="view-counts">Screen counts</button><button aria-controls="foundation">Foundation review</button>';
const review = document.createElement("section");
review.id = "foundation";
review.innerHTML = `
  <p>These six milestones cover workflows inside the original 55 views as well as work outside the UI. The labels describe the next review step. Foundation tracks formal acceptance separately.</p>
  <section class="review-filters" aria-label="Filter checklist">
    <input type="search" aria-label="Search checklist" placeholder="Find a workflow or milestone">
    <select aria-label="Next step"><option value="">All steps</option></select>
    <select aria-label="Session"><option value="">All sessions</option></select>
    <button type="button">Reset</button>
  </section>
  <p class="review-total"><output aria-live="polite"></output> · Open a related screen to try the demo or leave feedback.</p>
  <section class="review-rows"></section>
  <aside><strong>Separate app · Bethesda Audio Transcriber</strong><br>
    Adoption also covers model setup, playlist and search, batch transcription, export and the confirmation before clearing transcripts. This companion needs its own review, outside the four apps and the 17 CLI proposals.</aside>`;
dialog.append(switcher, counts, review);
const [showCounts, showReview] = switcher.querySelectorAll("button");
const [step, owner] = review.querySelectorAll("select");
const search = review.querySelector("input");
const list = review.querySelector(".review-rows");
// Link to the workflow itself when a starting screen has several distinct states.
const examplesByRow = {
  "04": [
    ["Original GAM bytes", "#scripts/jimmy/boy-genius/boy-genius-gam-level1-gam/0/contents"],
    ["Table exports", "#scripts/jimmy/lights/lights-dialogue-bm-front-sbt/0/export"]
  ],
  "05": [
    ["Bank members", "#assets/neversoft/files/disc/t2%2Fware.vab/members"],
    ["MIDI settings", "#assets/neversoft/files/disc/t2%2Fware.vab/midi"],
    ["N64 references", "#assets/neversoft/files/disc/t2%2Fware.vab/n64"]
  ],
  "06": [
    ["Stormhold saves", "#records/stormhold/saves/older"],
    ["Dawnstar monsters", "#records/dawnstar/saves/latest?source=file&section=Monsters&start=501"],
    ["Direct save", "#records/dawnstar/saves/latest?source=save"],
    ["Unreadable save", "#records/dawnstar/saves/older?state=unreadable"],
    ["Empty folder", "#records/stormhold/saves/latest?state=empty"],
    ["Shadowkey menu", "#dialogue/shadowkey/menus"],
    ["Reward", "#dialogue/shadowkey/menus?topic=temple-Init-3&replies=1"],
    ["No menu pages", "#dialogue/shadowkey-empty/menus"],
    ["PSP conversation", "#dialogue/psp/conversation"],
    ["No states", "#dialogue/psp-empty/conversation"]
  ],
  "10": [
    ["89 master reports", "#reports/nv/master/file/summary.txt"],
    ["Search dialogue reports", "#reports/nv/master/folder/dialogue_tree.txt?find=Boone"],
    ["Inspect CSV bytes", "#reports/nv/master/file/cells.csv?bytes=1"],
    ["Batch dump analysis", "#batch/nv"],
    ["Texture comparison", "#batch/nv/compare"]
  ],
  "12": [
    ["North doorway", "#maps/nv/travels/stormhold/1/paired/settings?folder=1&at=9-0-0-0"],
    ["All locations", "#maps/nv/travels/stormhold/0/plan/filters?folder=1&layers=10011"],
    ["Camera angle", "#maps/nv/travels/stormhold/2/scene/settings?folder=1&at=17-34-0-15&normal=1"],
    ["Map exports", "#maps/nv/travels/stormhold/2/scene/export?folder=1&at=17-34-0-15"],
    ["North Creek", "#maps/nv/travels/dawnstar/2/paired/filters?at=17-34-0-0"],
    ["Shadowkey zones", "#maps/nv/zones/shadowkey/azra/split/filters?folder=1"],
    ["Missing entity table", "#maps/nv/zones/shadowkey/azra/split/filters?folder=1&missing=1"],
    ["PSP zones", "#maps/nv/zones/psp/rhalta_2/split/filters"],
    ["PSP entrance", "#maps/nv/zones/psp/rhalta_1/split/inspection?pin=6"],
    ["Shadowkey files", "#assets/bethesda/zones/shadowkey/folder?file=azra.zmp"],
    ["PSP archive", "#assets/bethesda/zones/psp/file?file=Rhalta_2"],
    ["Path points", "#maps/nv/zones/shadowkey/crypt1/plan/filters?folder=1"],
    ["Zone only", "#maps/nv/zones/psp/anticlereob_5/plan/inspection"],
    ["Missing destination", "#maps/nv/zones/psp/daggerfallob_5/plan/inspection"]
  ],
  "13": [
    ["Source options", "#assets/awe/meshes/folder/convert"],
    ["Blender ZIP", "#assets/awe/meshes/folder/package"],
    ["Source JSON", "#assets/awe/meshes/folder/json"]
  ],
  "14": [
    ["Santa Monica · Split lighting", "#maps/t2/thaw/file/compare"],
    ["Santa Monica · Export scope", "#maps/t2/thaw/folder/night/export"],
    ["Terrain classes", "#maps/t2/gbc1/0/0/collision"],
    ["Height profile", "#maps/t2/gbc2/0/0/collision/folder"],
    ["Map copy", "#maps/t2/gbc3/0/1/art"],
    ["Tile state", "#maps/t2/gbc3/1/2/art"],
    ["Checked images", "#maps/t2/gbc3/1/2/art/images/0-1-1,1-2-0"],
    ["Collision overlay", "#maps/t2/gba2/0/0/overlay/folder"],
    ["Room layers", "#maps/jimmy/employee/c1l5s1/layers"],
    ["Dig Site", "#maps/jimmy/lights/l5d_digsite-ds_5/layers"],
    ["Chapter index", "#maps/jimmy/lights/chapters/location1e"],
    ["Marked cells", "#maps/jimmy/nightmare/sbhappy/layers"],
    ["Object table", "#maps/jimmy/nightmare/attackhud/inspection"],
    ["Folder export", "#maps/jimmy/lights/l1e_frymuseum-fm5_interior/export/batch"]
  ],
  "15": [
    ["ASE artwork", "#actors/jimmy/boy-genius/boy-genius-020/tiles"],
    ["Checked ASE files", "#actors/jimmy/boy-genius/boy-genius-004/list/boy-genius-003,boy-genius-004,boy-genius-005"],
    ["Shared GRN file", "#actors/jimmy/jimmy-negatron/jimmy-negatron-011/list/jimmy-negatron-002,jimmy-negatron-011"]
  ],
  "16": [
    ["Boone script", "#records/nv/SCPT/000B160B?view=simple"],
    ["New Vegas scripts", "#records/nv/SCPT/00173235?view=detailed"],
    ["Authored inventory", "#actors/nv/00092BD2/inventory"],
    ["Generated inventory", "#actors/nv/00147404/generated"]
  ],
  "17": [
    ["New Vegas · Choose a recording", "#dialogue/nv/play?voice=choose"],
    ["New Vegas · Missing language", "#dialogue/nv/play?voice=missing"],
    ["New Vegas · Other plugin", "#dialogue/nv/play?voice=other"],
    ["Morrowind · Stored voice path", "#dialogue/mw/lines?topic=4&row=0"],
    ["AWE · Review WAV export", "#dialogue/jimmy/lights/table/topic%3A2/line%3A1%3A1/export"],
    ["AWE · Missing recording", "#dialogue/jimmy/lights/table/topic%3A233/line%3A44%3A3"],
    ["AWE · Ambiguous recording", "#dialogue/jimmy/lights/table/topic%3A273/line%3A47%3A1"]
  ]
};
const labels = { Design: "Design pass", Native: "Check in app", Program: "Program work" };
for (const [key, label] of Object.entries(labels)) {
  step.add(new Option(label + " (" + rows.filter(row => row[2] === key).length + ")", key));
}
for (const session of ["Foundation", "Adoption", "Bethesda", "Neversoft"]) owner.add(new Option(session, session));
function add(parent, tag, text, cls) {
  const el = document.createElement(tag);
  if (cls) el.className = cls;
  if (text) el.textContent = text;
  parent.append(el);
  return el;
}
function render() {
  list.replaceChildren();
  let last = 0, count = 0;
  const q = search.value.trim().toLowerCase();
  rows.forEach(([m, session, status, title, detail, links], index) => {
    const name = "M" + m + " · " + milestones[m-1];
    if (step.value && step.value !== status || owner.value && owner.value !== session) return;
    if (![name, title, session, detail, ...Object.values(links),...(examplesByRow[String(index + 1).padStart(2, "0")]||[]).map(([label])=>label)].join(" ").toLowerCase().includes(q)) return;
    if (m !== last) add(list, "h3", name);
    last = m;
    count++;
    const row = add(list, "article");
    const id = String(index + 1).padStart(2, "0");
    row.id = "foundation-" + id;
    add(row, "span", id, "review-index");
    const body = add(row, "section");
    add(body, "h4", title);
    add(body, "p", detail);
    if (Object.keys(links).length) {
      const screens = add(body, "nav");
      screens.setAttribute("aria-label", "Related screens for " + title);
      for (const [n, text] of Object.entries(links)) {
        add(screens, "a", text).href = "?shot=browser-" + n.padStart(2, "0");
      }
      for (const [text, hash] of examplesByRow[id] || []) {
        add(screens, "a", text).href = "demo/index.html" + hash;
      }
    }
    const meta = add(row, "section", "", "review-meta");
    add(meta, "strong", labels[status], "step-" + status);
    add(meta, "span", session);
  });
  review.querySelector("output").value = count + " of " + rows.length + " rows";
  if (!count) add(list, "p", "No matches. Reset the filters to see all six milestones.");
}
function switchMode(isReview) {
  counts.hidden = isReview;
  review.hidden = !isReview;
  showCounts.setAttribute("aria-pressed", String(!isReview));
  showReview.setAttribute("aria-pressed", String(isReview));
  dialog.scrollTop = 0;
}
search.oninput = step.onchange = owner.onchange = render;
review.querySelector("button").onclick = () => {
  search.value = step.value = owner.value = "";
  render();
  search.focus();
};
showCounts.onclick = () => switchMode(false);
showReview.onclick = () => switchMode(true);
const direct = new URLSearchParams(location.search).get("view") === "foundation";
render();
switchMode(direct);
if (direct && !dialog.open) dialog.showModal();
