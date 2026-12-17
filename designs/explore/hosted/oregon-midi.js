// SPDX-License-Identifier: 0BSD
// Hosted concept only. The catalog contains file metadata without any performance data.
import { h, action, note, choice } from "./panes.js";
import { timeline } from "./timeline.js";

const choices = ["Frontier.sf2", "Dusk.sf2", "Riverside.dls"];
let selected = choices[0];
export const currentBank = () => ({name: selected});
export const duration = row => Math.floor(row.frames / 44100 / 60) + ":" + String(Math.floor(row.frames / 44100) % 60).padStart(2, "0");

export async function addSongs(model, scope) {
  const response = await fetch("./models/oregon-assets/track-info.json");
  if (!response.ok) throw Error("Could not open the sequence catalog.");
  const entries = await response.json();
  const songs = entries.filter(row => scope === "folder" || row.name === scope)
    .map(row => ({ ...row, id: row.name, type: "MIDI", kind: "LooseMid", lang: "Win95", convertible: true }));
  return { ...model, rows: [...(model.rows || []), ...songs] };
}

export function bankControls(changed) {
  const status = note(selected);
  const container = h("div", "ot-bank", action("MIDI sound bank…", open), status);
  let dialog;
  function open() {
    if (dialog?.open) return;
    dialog = h("dialog", "pref-dialog ot-bank-dialog");
    dialog.setAttribute("aria-label", "MIDI sound bank");
    const list = choice("SoundFont (.sf2) or DLS bank", choices, () => {}, choices.indexOf(selected));
    const file = h("input");
    file.type = "file"; file.hidden = true; file.accept = ".sf2,.dls";
    file.onchange = () => {
      const name = file.files[0]?.name;
      if (!name) return;
      if (!choices.includes(name)) {
        choices.push(name);
        list.add(new Option(name, list.options.length));
      }
      list.selectedIndex = choices.indexOf(name);
    };
    dialog.append(h("h2", "", "MIDI sound bank"), note("Preview the file selection. This concept does not read or upload the file."),
      h("div", "ot-bank-choice", list, action("Browse…", () => file.click())), file,
      h("div", "ot-bank-actions", action("Review default", () => list.selectedIndex = 0),
        action("Apply", () => {
          selected = choices[list.selectedIndex];
          status.textContent = selected;
          dialog.close();
          changed();
        }, "primary"), action("Close", () => dialog.close())));
    dialog.onclose = () => dialog.remove();
    document.body.append(dialog);
    dialog.showModal();
  }
  return {container, open, retire: () => dialog?.close()};
}
export function pianoRoll(song) {
  return h("span", "ot-file-icon", song.tracks + " tracks");
}
export function listen(song, host, play) {
  host.append(note("Sound bank · " + selected));
  return timeline(host, song.frames / 44100, {play, noStrip:true}).pause;
}
export function renderSong() {
  throw Error("Audio conversion requires the desktop app.");
}
