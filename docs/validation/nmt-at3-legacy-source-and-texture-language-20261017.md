# NMT legacy AT3 and texture language checkpoint

NMT `6c1a75ea472b8f249c83ba14ecab096f37a60d53` retains exact Shared `9dc5490df1f82923ed7563bda6a2322c495c5a4c`.
Legacy AT3 source metadata now uses the existing bounded stream reader. Texture
list statuses, badges and tooltips follow the existing live language catalog.

Normal Release/Full portable-tests and Windows builds passed with 934 and 293
warnings, zero errors and no changed-file findings. All 36 affected AT3 cases
passed, including 11 new cases. Seven source/PE/PDB occurrences and test deployment
match. Original 312 status records, staging and 26 protected hashes remain.

Native language/selection/preview acceptance, real codecs, archives, listening,
other platforms, publishing and full migration remain open. No GUI was opened.
See the [receipt](nmt-at3-legacy-source-and-texture-language-20261017.json).

Four closed logs totaling 971127 bytes were retired only after
full readback of the 64741-byte evidence archive. No payloads were copied.
