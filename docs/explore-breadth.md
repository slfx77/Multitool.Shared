# Explore breadth (Phase 2, closing M1.1's limit)

M1.1 established that one Explore source populates the destinations each application implements,
and recorded its own limit: *"each application was measured against one or two source kinds rather
than every archive family it supports; the four probes are reusable for the rest."*
[explore-matrix.md](explore-matrix.md) carries that original measurement. This is the rest.

## The denominator M1.1 never had

Before any run, what "every source kind" means was settled from source rather than from memory.
Every application gets loose folders from the shared `FolderAssetSource` and adds exactly one
`IAssetSource` of its own.

| Application | Own source | Kinds it reaches | Measured by M1.1 |
| --- | --- | ---: | ---: |
| NMT | `ExploreArchiveSource` → `ArchiveFileSystem.TryOpen` | **19** archive families | 2 (+ folder) |
| BMT | `BethesdaBrowseSource` → `TryOpenGameArchive` / `TryOpenGameRoot` | **13** classic games (+ folder, + plugin) | 1 |
| AWT | `InstallShieldAssetSource` | **2** cabinet generations (+ folder) | 1 generation (+ folder) |
| OTV | `OregonAssetSource` | **1** source class, two input shapes | both |

Census artifact: `TestOutput/pending-navigation/explore-breadth-v1/source-kind-census.json`.

Two entries there are corrections to what the matrix implied:

- **AWT is not one cabinet kind.** The matrix reads "InstallShield 5/7 cabinets", which sounds like
  one thing. The corpus disagrees: 15 cabinets carry the IS5 header version `0x00015201` and 10
  carry the IS7 version `0x00017000`, and M1.1 measured an IS5 one (Jimmy Neutron `data1.cab`). Two
  parser paths behind one source, one of them unmeasured. A further **53** `.cab` files in that
  corpus begin `MSCF` — Microsoft cabinets this source does not claim at all.
- **OTV's breadth is genuinely closed**, verified in source rather than assumed: `ExploreWorkspace`
  constructs exactly one `OregonAssetSource` for any input, folder or file, and M1.1 measured both
  input shapes plus a second folder layout.

Three NMT families — `Gob`, `Pak`, `Sdat` — have no corpus file at all and are a named gap, not a
result.

## Method, and one instrument that had to be discarded

Each run launches one application against one source, selects each destination in turn, and reads
**that destination's own catalog control**. Counts are realized rows paired with the scroll
pattern's vertical view size; a virtualized list realizes only what is on screen, so this is never
a catalog total.

The generic `measure-explore-crossing.ps1` sweep is **not** used, and the reason is worth recording
because this run reproduced it. Fourteen NMT families were first measured with that sweep and every
one returned `data=True maps=True assets=True` with either 10 or 57 "catalog entries" — including a
**1-byte** `url.dat`. It counts the application's own navigation menu and the shell's always-mounted
destination ids, so it returns the same answer for a 1-byte file and a 167 MB archive. Those 14 runs
are retained as corroboration of that defect, not as data. The per-application probes
(`probe-nmt-crossing.ps1`, `probe-bmt-crossing.ps1`, `probe-awt-crossing.ps1`) are the instrument;
under them the same 1-byte file correctly reports nothing.

**A second correction, to my own method.** The first per-destination pass picked the *smallest*
non-empty file per family, for speed. That systematically selects the least likely member of a
family — a 1-byte `url.dat` for Zodiac, an 82-byte `table.raw` for J2ME resources, a Java test
library for `.jar` — so "populated nothing" said more about the file than about the family. Every
family that came back empty was re-run with the largest candidate under `Sample/Builds`, and four
of them then populated. **A destination that populates nothing is therefore reported as a statement
about the representative, never about the family**, unless that file is confirmed to be a member.

## NeversoftMultitool: 14 families swept

Two representatives per family where the first produced nothing. `Pre` and `Wad` were already
measured by M1.1 and are not repeated here.

| Family | First representative | Data | Maps | Assets | Second representative | Data | Maps | Assets |
| --- | --- | ---: | ---: | ---: | --- | ---: | ---: | ---: |
| Bon | `newspapr.bon` | none | none | none | `createFS.BON` | none | none | none |
| CompressedPre | `audiocodec.prx` | none | none | none | `BAscn.prx` | none | 2 / 100% | 2 / 100% |
| Cut | `VC_02.cut` | none | none | none | `SJ_01A.cut` | none | none | none |
| Ddx | `SkClub_O.DDX` | none | none | none | `SkCon.DDX` | none | none | none |
| Dtrz | `game_data.dz` | 13 / 100% | 22 / 75.9% | 48 / 4.1% | — | — | — | — |
| Gba | `…Sk8land (USA).gba` | none | 12 / 100% | 16 / 99.4% | — | — | — | — |
| J2meResource | `table.raw` | none | none | none | `BLANK.RAW` | none | none | none |
| Jamdat | `game.0` | none | none | none | `game.0` (larger) | none | none | none |
| Jar | `hamcrest-core-1.3-sources.jar` | none | none | none | `original.jar` | none | none | 48 / 15.3% |
| N64 | `…Pro Skater (USA).z64` | 9 / 100% | 32 / 52.2% | 48 / 1.1% | — | — | — | — |
| Nds | `…Sk8land (USA).nds` | none | 16 / 100% | 48 / 8.1% | — | — | — | — |
| Pkr | `data.pkr` | 50 / 24.1% | 51 / 24.6% | 48 / 3.0% | — | — | — | — |
| Zip | `SLUS-21444_logs.zip` | none | none | none | `original.zip` | 13 / 100% | 22 / 75.9% | none |
| Zodiac | `url.dat` | none | none | none | `THSL.dat` | none | none | 6 / 100% |

**9 of the 14 populate at least one destination.** Combined with M1.1's `Pre`, `Wad` and folder
runs, **11 of NMT's 19 families are now shown to cross into at least one destination**.

Five produced nothing under either representative — `Bon`, `Cut`, `Ddx`, `J2meResource`, `Jamdat`.
Each had two representatives tried and neither is confirmed to be a member of its family, so this
is an open question about those files, **not** a finding that the family carries nothing. `BLANK.RAW`
in particular was selected from a PlayStation build and is unlikely to be a J2ME resource at all.

One pairing worth noting rather than passing over: `Dtrz`'s `game_data.dz` and `Zip`'s
`original.zip` return the identical 13 / 22 shape, and both live under the same N-Gage variant hash
`427a75ca…`. They are the same content reached two ways, not two independent confirmations.

## BethesdaMultitool: all 13 classic games swept

M1.1 measured exactly one BMT source, the retail `FalloutNV.esm` through `--file`.
`BethesdaBrowseSource` also reaches thirteen classic games, each detected from an install root
rather than from a file extension. `--asset-source` is the picker-free Explore equivalent of
`--file`, which is what makes this scriptable without driving a modal picker.

| Game | Data | Maps | Assets |
| --- | ---: | ---: | ---: |
| Arena | 1 / 100% | none | 138 / 1.7% |
| Battlespire | none | none | 16 / 97.7% |
| Daggerfall | none | none | 9 / 100% |
| Redguard | none | none | 3 / 100% |
| Dawnstar | 42 / 40.2% | none | 70 / 22.5% |
| Stormhold | 41 / 41.2% | none | 77 / 20.4% |
| Shadowkey | none | none | 2 / 100% |
| Oblivion Mobile | none | none | 2 / 100% |
| Oblivion PSP | 1 / 100% | none | 79 / 17.3% |
| Fallout 1 | none | none | 19 / 82.9% |
| Fallout 2 | none | none | 15 / 100% |
| Fallout Tactics | none | none | 4 / 100% |
| Fallout: Brotherhood of Steel | none | none | 4 / 100% |

**All 13 populate at least one destination, all exit 0.** Every one populates Assets; four also
populate Data, two of them through `ClassicActorList` rather than the record browser.

**Maps is empty for all thirteen, and that is the result rather than a gap in it.** BMT's Maps
destination publishes exact totals for the retail plugin — Worldspaces 14, All Cells 30,497,
Interiors 388 — and nothing for any classic game. The worldspace map is plugin-specific; a classic
install root has no worldspace for it to show. M1.1's claim that "one source feeds Data, Maps and
Assets" holds for the plugin kind and does not generalise to the classic ones, which is exactly the
sort of thing measuring one source kind could not have revealed.

## AweMultitool: the second cabinet generation, and one that is declined

| Case | Source | Data | Maps | Assets | Maps suppressed |
| --- | --- | ---: | ---: | ---: | --- |
| InstallShield 7 | `SpongeBob BfBB data1.cab` | 80 / 1.3% | none | 80 / 1.3% | yes |
| Microsoft MSCF | `engine32.cab` | none | none | none | no |

**IS7 opens and populates**, resolving its header volume to `data1.hdr` and routing content to
`Archive.Entries`, with Maps and all six panes correctly suppressed because an archive is open —
the same behaviour M1.1 recorded for IS5. Both cabinet generations are now measured.

**An MSCF cabinet is declined**, and the way it declines is worth recording: the source path reads
back empty, no catalog realizes anything, and Maps is *not* suppressed, because no archive
workspace was created at all. The window therefore presents a full, empty shell rather than an
error. Whether that is the right presentation is an owner question, not a defect this phase rules
on; as a crossing measurement it is simply "declined, no catalog". Fifty-three of the corpus's 83
`.cab` files are MSCF.

## Where breadth stands

| Application | Kinds | Measured before | Measured now | Remaining |
| --- | ---: | ---: | ---: | --- |
| NMT | 19 families | 2 | **16** | 3 absent from the corpus (`Gob`, `Pak`, `Sdat`) |
| BMT | 13 games + plugin | 1 | **14** | none of the detected set |
| AWT | folder + 2 cabinet generations | folder + IS5 | **all 3** | none |
| OTV | folder + managed PE | both | **both** | none |

"Measured" means a run happened and its outcome was recorded, including the five NMT families whose
two representatives each produced no catalog. Those five are an open question about the files, not
a finding about the families.

**Named gaps.** `Gob`, `Pak` and `Sdat` have no corpus file of any size, so no representative can be
chosen; they remain unmeasurable here rather than unmeasured by choice. The five NMT families that
produced nothing need a representative confirmed by `ArchiveTypeDetector` rather than chosen by
size. Nothing in this phase makes any pixel, rendering or parity claim — the exit clause is crossing
and catalog population only.

Artifacts: `TestOutput/pending-navigation/explore-breadth-v1/` — `source-kind-census.json`,
`explore-breadth-v1.json`, and one receipt per run.
