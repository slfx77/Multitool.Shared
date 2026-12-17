# Reader layering (M2.3)

## Current Shared policy

The October 29 policy classifies concrete codecs, glTF/GLB conversion, ISO and
RenderWare readers, FFmpeg, and Khronos glTF validation as format implementations.
Format-neutral source IO and decoded-session ownership remain common services;
media categories remain isolated peers. Provider and decoder selection occupies
the dispatch tier. Shared has no game-adapter implementation in this scope; those
belong to the consumer policies. Scope and mandatory classification are unchanged,
and no allowance was added.

The October 29 repair (`bbdde5d5`) closed the 13 dependency records across five
file pairs. `ImageAlphaAnalyzer`, `ImageFrameCensus` and `Png/NativePngTransform`
now call the format-neutral dimension and allocation helpers on `ImageFramePolicy`.
`ImageFrameDecoder` retains forwarding entry points for compatibility. Alpha analysis
still preserves its static-PNG path and complete-image fallback; no duplicate scanner
or additional acceptance limit was introduced. The recorded post-repair gate judged
14,265 dependencies across 1,430 files with zero violations, issues, unclassified
files or allowances. The earlier 31 peer violations and 103 unclassified files
describe a superseded policy, not 134 demonstrated implementation defects.

The November 19 source check confirms that those three files no longer depend on
decoder dispatch. Recent DDS and image-header extractions now have exact format-tier
entries in the [policy](../src/Slfx77.Multitool.DevTools/policies/shared-layering.json),
matching the implementations they were extracted from. `DdsStreamReader` and
`ImageHeaderStream` remain lower-level borrowed-stream helpers. No broad pattern or
allowance hides future crossings. The focused `SharedImageLayeringTests` check uses
current DDS source and the actual policy, including a negative control that removes
the header classification. November 19 qualification passed that gate case and 97
production image cases, with no skips: `ImageAlphaAnalyzerTests`,
`ImageFrameDecoderTests`, `ImageFrameSelectionTests`, `PngNativeColorTransformTests`
and `PngStreamNormalizationTests`. Both affected test projects built under the
Development profile; no image production implementation was changed for this refresh.

The historical inventory referenced by WORKING-STATE is absent from this restored
checkout. The focused checks are not a refreshed whole-repository gate: a new complete
inventory and judgement remain outstanding, with the static-analysis limits below.

## Current Bethesda policy

The canonical policy adopts the exact change from `940cc1e` against Bethesda
`b29007b2`: five of nine allowance pairs are repaired. `ArchiveEntry` belongs to
the contract layer; archive extraction uses format-tier interfaces; plugin
identity resolution now lives beside ESM parsing. The four retained pairs are:

- `BsaExtractor` → `FormatRegistry`
- `ArchiveReader` → `ArchiveProbe`
- `RecordParser` → `Tes3RecordParser`
- `IndexedBitmap` → `DecodedTexture`

The existing Bethesda report under
`TestOutput/phasef-quality-20260928/devgate/layering.json` records 2,321 classified
files, 47,221 judged dependencies, zero unclassified files/issues/violations,
and four applied allowance pairs covering 18 dependency records. Foundation
reviewed the five repairs in committed source and checked that the exact adopted
policy matches the report's remaining allowances. It did not repeat the source
inventory, application build or suite. Policy/report hashes and scope are in
Shared `TestOutput/archive-waveform-20260914/LayeringPolicyAdoption01/result.json`.

M2.3 remains incomplete: four allowance pairs still need application-owned
repairs, and static analysis does not establish runtime layering. Earlier
measurements below retain their original source and scope.

M2.3 reads "organize readers and conversion: media category, then format, then game-specific
adapters." Its recorded acceptance was "dependency checks", which cannot be run: `multitool-dev
dependencies check` validates central NuGet versions and has no way to express a layering rule. The
enforcement that acceptance names did not exist. It does now, and running it changed what M2.3's
remaining work is.

## The enforcement

`multitool-dev layering --layers POLICY (--inventory JSON | --root PATH) [--out PATH]` judges every
resolved first-party dependency the source inventory recorded against an ordered layering, and exits
`0` clean, `1` on a violation or a configuration problem, `2` when the inventory is incomplete.

It works because the inventory already carries what a layering rule needs: every authored callable
records its declaring file, every `call` and `type-signature` edge connects identities that map back
to those files, and — added for this — every `contains-type` ownership edge now carries its declaring
path, so a type is attributable to a file even though a type node has none. A partial type yields one
ownership edge per declaring file, which keeps the split visible rather than collapsing it.

Layers are declared most general first. A game adapter may depend on a format and a format on a media
category; the reverse is a `layer-order` violation. `isolatePeers` additionally rejects one pattern of
a layer depending on a different pattern of the same layer, which is what keeps sibling game adapters
apart — a rank comparison alone cannot see that crossing. A pattern uses `*` inside one segment, `**`
across segments, and a trailing `/` for a directory and everything beneath it; the pattern naming the
most leading segments literally claims a file, so a nested layer needs no exclusion written into its
parent.

### What it does not see

The report carries this list rather than leaving it implied. Only resolved first-party `call` and
`type-signature` dependencies are judged: reflection, dynamic dispatch, string-named types,
dependency-injection wiring and build-time composition are invisible to it. A
`declared-target-runtime-dispatch` call names the interface the caller was written against, not the
implementation that runs, so the layer judged is the contract's. A file no layer claims is reported,
never assumed correct, and its dependencies are judged in neither direction. Every edge set aside is
counted by reason in the report's `edgeCensus`, so coverage is a number rather than an impression.

**A clean result means no resolved first-party dependency crosses the layering. It is not a claim
that the layering holds at runtime.**

### A coverage limit found later — which also undercounted this page's own result

`SourceAnalyzer` deliberately refuses to bind a `ProjectReference` that carries
`AdditionalProperties`, recording it as an unresolved edge. That is exactly the cross-target-framework
pinning pattern this codebase uses for **every** WinUI reference — all four applications pin shared
WinUI that way, and the ControlGallery pins both WinUI and Direct3D12. Where it applies, no call into
the referenced project resolves at all: the gallery's own figures are **2,003 of 3,639 call edges
unresolved, 55%**.

So this rule is blind across those references, and a *cross-repository* layering question — "does
this application reach into shared WinUI's internals?" — cannot be asked of it today.

The shared `Core`/`Media` measurement is unaffected: `Media` references `Core` with a plain
`ProjectReference`, and re-running after the fix gives the identical 497 judged, 0 violations.

**The BMT measurement was affected, and by more than half.** I first reasoned it was safe because its
scope is one project — but BethesdaMultitool's own references to its sibling projects use the same
pinned form, and an unbound reference degrades type inference across the whole compilation, not just
at the boundary. Re-measuring after the resolver fix:

| | Before the fix | After |
| --- | ---: | ---: |
| Scoped files classified | 1,952 | **2,209** |
| First-party dependencies judged | 21,203 | **46,009** |
| Distinct crossings | **7** | **15** |

So **the 7 recorded below was an undercount**, caused by the very blind spot found afterwards. Four
crossings and four files were invisible, not absent. The count is corrected here rather than the
earlier figure being edited away; the fix is commit `710ad0d`'s successor, and the earlier run is
retained as `bmt-layering-v1.json`.

### Evidence that the rule is not vacuous

Forty cases cover it (19 layering, 21 pattern), all against one really analyzed fixture repository
rather than a hand-built graph. The fixture carries legal dependencies (game adapter to format,
format to media) and illegal ones (media to game adapter, media to format) at the same time, so a
clean verdict on the legal pairs is part of every assertion.

- Re-running the same inventory against a policy whose layers are declared in the opposite order
  produces the exact complement: every dependency previously accepted is rejected and every one
  previously rejected is accepted.
- Mutating the rule so it names only inversions of more than one rank turns four cases red.
- One fixture dependency has no call site at all — a property type — and is still caught, which is
  what the `contains-type` path change buys.

## Measured: BethesdaMultitool

Inventory: 56,342 authored callables across 18 project/framework evaluations, `complete: true`, zero
coverage errors. Policy: [`bethesda-layering.json`](../src/Slfx77.Multitool.DevTools/policies/bethesda-layering.json).

| | |
| --- | --- |
| Scoped files, all classified | **2,209** (0 unclassified, with `requireEveryScopedFileClassified`) |
| First-party dependencies judged | **46,009** |
| Distinct source-level crossings | **15** |
| Recorded entries | 30 — each crossing appears once per target framework, and BMT has two |

### The taxonomy as recorded is wrong, and the tree is not disordered

The first run against the three layers M2.3 names produced **296** crossings. Almost all of them were
one misclassification each:

- `Core/Media/Sprite/` is a single file, `SpriteRenderPipeline.cs`, and it alone accounted for **146**
  of the 296, reaching eight game adapters and three formats. It is a cross-game orchestrator living
  in a media-category directory.
- `Core/Formats/Archives/` accounted for **126**. It is not a media category: it holds `IArchiveBackend`
  (a contract), sixteen per-format and per-game backends, and `ArchiveProbe` (a dispatcher).

Naming the two tiers the taxonomy omits — a **contract** tier below the media categories and a
**dispatch** tier above the game adapters — took 296 crossings to **16** without moving a single file.
Adding `Core/Imaging/` to scope and classifying `DaggerfallTextureFile.cs` as the format it is (a
`TEXTURE.nnn` reader depending only on `Core/Imaging`, which Redguard legitimately reuses because
Redguard ships the same XnGine archives) took it to **7**.

So M2.3's premise does not survive measurement. The reader tree is not a flat mixture needing 2,258
files moved; it is already ordered to within **15 dependencies out of 46,009**, and what it actually
needed was a taxonomy with the right number of tiers. (That 296 → 16 → 7 path was walked against the
pre-fix inventory. Re-running every step against the corrected one is not necessary to reach the
same conclusion — the two omitted tiers account for the same misclassifications either way — but the
residue is 15, not 7.)

| Layer | Files | What it is |
| --- | --- | --- |
| `contract` | 10 | `IFileFormat`, `IFileConverter`, `IFileRepairer`, `IDumpScanner`, `IGapAssessor`, `FileFormatBase`, `ConversionResult`, `IArchiveBackend`, the two disc sector-source interfaces |
| `media-category` | 28 | `Core/Media/`, `Core/Imaging/`, `Formats/Audio`, `Formats/Dialogue`, `Formats/Subtitles` |
| `format` | 1,645 | 27 format directories, `DaggerfallTextureFile.cs` |
| `game-adapter` | 227 | 10 game directories, peers isolated |
| `dispatch` | 42 | `Formats/Archives/`, `DiscImageBackend.cs`, `Formats/Classic/`, `FormatRegistry.cs`, `Core/Media/Sprite/` |

### A classification the tool rejected

`Bsa/Index/ArchiveReader.cs` documents itself as a "unified read-only accessor over a Bethesda game
archive, chosen by content probe", which reads exactly like the dispatch tier. Classifying it there
raised the count from 7 to 33: seven format and game-adapter files — Arena, Battlespire (two),
Daggerfall, Nif (two), Papyrus — legitimately consume it, and all seven became illegal. It is a reader
facade, not a dispatcher. The defect is its own call to `ArchiveProbe.Open`, not its position. This is
recorded because the measurement corrected the classification, not the other way round.

### The seven crossings

Each is recorded as an allowance carrying its reason, so the gate passes today at exactly these and an
eighth fails immediately. An allowance reports how many dependencies it covered: a zero means it is
dead and can be deleted, a rising number means it is widening. **Recorded is not fixed** — this is
M2.3's residue, and the row in `program.md` says so.

**Four of the fifteen became visible only after the resolver fix**, and they are the most
structurally interesting of the set:

| From | To | Disposition |
| --- | --- | --- |
| `Formats/Archives/IArchiveBackend.cs` | `Formats/Bsa/Index/ArchiveReader.cs` | pending-move — the archive contract aliases `ArchiveReader.ArchiveEntry` **on its first line**, so the bottom tier cannot compile without a type nested inside the format tier. That entry record is every backend's shared vocabulary and belongs beside the contract |
| `Formats/Bsa/Index/ArchiveReader.cs` | `Formats/Archives/Ba2Backend.cs` | pending-inversion — the facade type-tests its own backend (`Backend is Ba2Backend`) to expose a format-specific extractor |
| `Formats/Bsa/Index/ArchiveReader.cs` | `Formats/Archives/BsaBackend.cs` | pending-inversion — same pattern, through `Backend as BsaBackend` and a `BsaFileRecord` test |
| `Media/Audio/Dialogue/DialoguePluginIdentity.cs` | `Formats/Esm/Parsing/EsmFileHeader.cs` | pending-inversion — the crossing already recorded against `EsmParser`, reaching its returned header type too. The name appears **nowhere in the source**; it arrives by inference on the parser's return value, which is exactly why it stayed hidden while type resolution was degraded |

Four small top-level files — `BatchConversionResult.cs`, `FileCategory.cs`, `FormatSignature.cs`,
`ParseResult.cs` — became visible at the same time and are now classified into the contract tier
beside `ConversionResult.cs`.

The eleven recorded before the fix:

| From | To | Count | Disposition |
| --- | --- | --- | --- |
| `Formats/Bsa/Extraction/BsaExtractor.cs` | `Formats/FormatRegistry.cs` | 4 | pending-inversion — conversion reaching out of a reader directory mid-extraction; inject the converter the caller already chose |
| `Formats/Bsa/Index/ArchiveReader.cs` | `Formats/Archives/ArchiveProbe.cs` | 2 | pending-inversion — a reader facade selecting its own backend through the dispatch probe |
| `Formats/Esm/Parsing/RecordParser.cs` | `Formats/Tes3/Tes3RecordParser.cs` | 4 | pending-inversion — the clearest format-into-game-adapter inversion in the tree; `ParseAll` is the method the FNV census measures, so that census must gate the fix |
| `Core/Imaging/IndexedBitmap.cs` | `Formats/Dds/DecodedTexture.cs` | 2 | pending-move — owner question: does `DecodedTexture` belong in the media category, or the conversion beside DDS? |
| `Core/Media/Audio/Dialogue/DialoguePluginIdentity.cs` | `Formats/Esm/Parsing/EsmParser.cs` | 2 | pending-inversion — a dialogue service parsing an ESM header it should be handed |

Ratchet verified twice, once per measurement: deleting an allowance turns the run red with exactly
that crossing's entries and exit 1.

## Measured: AweMultitool

Inventory: 3,661 authored callables across 5 project/framework evaluations, `complete: true`, zero
coverage errors. Policy: [`awe-layering.json`](../src/Slfx77.Multitool.DevTools/policies/awe-layering.json).

| | |
| --- | --- |
| Scoped files, all classified | **215** (0 unclassified) |
| First-party dependencies judged | **2,768** |
| Recorded crossings | **2 file pairs**, 8 entries across two target frameworks |

**The same lesson as BethesdaMultitool, for the third time: the taxonomy, not the tree.** A first
pass with media-category → format → game-content gave **98** entries over 26 file pairs. Two
misclassifications explained almost all of them, and both were settled by reading what the code says
about itself rather than by where it sits:

- **`Formats/Omt/` is a container, not a peer format.** `OmtFile` describes itself as reading "the
  `.omt` object databases that hold this game's bitmaps, sounds, meshes and materials" — so every
  media category legitimately reads *through* it, and it belongs below them rather than beside them.
- **`Formats/Archives/` mixes vocabulary with dispatch**, exactly as BMT's does. `ArchiveEntry`,
  `ArchiveExtractionPath`, `CarvedAsset`, `CarvedKind` and `CarvedOrigin` are the shared nouns every
  other tier needs; only `OmtCarver` and `InstallShield/` actually dispatch.

Naming a **container** tier and moving that vocabulary into the primitive tier took 98 entries to
14, over 4 file pairs, without moving a file.

**One of those four is itself an M2.3 finding.** `Formats/Omt/OmtAssetWriter.cs` is filed in a reader
directory but documents itself as "writes one extracted asset to disk, in the layout every other
path in the tool uses… both the CLI verbs and the GUI export through here." That is conversion
living inside a reader directory — precisely what
[brainstorming-coverage.md](brainstorming-coverage.md)'s "keep conversion outside reader
directories" row targets. It is classified as dispatch by role, and the file move is pending.

| From | To | Disposition |
| --- | --- | --- |
| `Formats/Audio/AudioCatalog.cs` | `Formats/Archives/OmtCarver.cs` | pending-inversion — a media category reaches the carver that recovers assets from a container, so it knows *how* extraction happens instead of being handed what was extracted |
| `Formats/Canvas/CanvasCatalog.cs` | `Formats/Archives/OmtCarver.cs` | pending-inversion — the same crossing from the canvas category |

Layer sizes: primitive 9, container 5, media-category 79, format 70, game-content 41, dispatch 11.
Ratchet verified: deleting the `AudioCatalog` allowance turns the run red with exactly its entries
and exit 1.

## Measured: OregonTrailViewer

Inventory: **1,057 callables, 10,090 edges**, `complete: true`. Policy:
[`oregon-layering.json`](../src/Slfx77.Multitool.DevTools/policies/oregon-layering.json).

| | |
| --- | --- |
| Scoped files, all classified | **54** (0 unclassified) |
| First-party dependencies judged | **998** |
| Recorded crossings | **1 file pair**, 6 entries |

**This is the fourth data point, and it is the one that settles what NeversoftMultitool means.**
Three of the four trees layer cleanly once the taxonomy has the tiers they actually have; NMT is the
outlier, not the rule. Had OTV also failed to layer, the honest conclusion would have been that the
rule fits BMT and AWT by luck.

**My prediction was wrong and is recorded as such.** OTV is the cleanest repository of the four, so
I predicted fewer than 30 crossings on the first pass. It gave **70**. The prediction was stated
before the run precisely so it could be wrong in the open.

All 70 came from three of my own misclassifications, each settled by what the file says about
itself, and fixing them gave **6**:

- **`IResourceContainer` is a contract, not a container.** It is "a format-agnostic view over an
  executable's resource section… implemented by both `PeResources` and `NeResources`" — an interface
  that the concrete readers implement, so it belongs at the bottom with the vocabulary. This is
  BethesdaMultitool's omitted **contract** tier appearing again in a completely different tree.
- **`ResourceContainer` is a factory, not dispatch.** Its summary says it "detects a binary's
  resource-container format and **dispatches** to the appropriate managed loader", and I read the
  word as the tier. What it dispatches is format detection: it *returns* an `IResourceContainer`, so
  it sits at container level, below the twelve converters that consume it. **The word "dispatch" in
  a summary is not evidence of the dispatch tier** — that mistake alone was 40 of the 70.
- **`SoundFontCache` is conversion.** It caches a converted SF2 produced from the DLS source and has
  exactly one consumer, `MidiToWavConverter`.

### The one crossing

| From | To | Disposition |
| --- | --- | --- |
| `Converters/RawBitmapManifestWriter.cs` | `GameFolderScanner.cs` | pending-move — the writer calls `GameFolderScanner.IsRiffWaveResource` and `IsLikelyTextResource`, which are content-classification predicates rather than scanning. They belong beside the resource vocabulary; the crossing is the misplacement, not the call |

That is the same finding shape as AweMultitool's `OmtAssetWriter` — code filed by directory rather
than by role — and like it, the repair is a move that belongs to the cutover.

**Stated limit.** OTV's two `ProjectReference`s into `shared/Multitool.Shared` resolve outside the
scanned source roots, exactly as BethesdaMultitool's do, so dependencies into the shared library
leave authored source and are counted rather than judged. Each repository's layering is judged over
its own source; the shared library is covered by its own policy.

### Ratchet

0 violations, 6 permitted, exit 0. Removing the allowance gives **exit 1**. Reversing the declared
layer order gives **786** violations, so the clean result is not vacuous.

## Measured: NeversoftMultitool — the tree that does not admit a linear layering

Inventory: **32,575 callables, 318,284 edges**, `complete: true`, zero coverage errors. Policy:
[`neversoft-layering.json`](../src/Slfx77.Multitool.DevTools/policies/neversoft-layering.json).

| | |
| --- | --- |
| Scoped files, all classified | **1,477** (0 unclassified) |
| First-party dependencies judged | **22,069** |
| Layers | **8** |
| Recorded crossings | **474 entries over 120 file pairs**, every one dispositioned |

**This is the first tree where naming the right tiers did not resolve it, and that is the result.**
BethesdaMultitool went 296 → 15 and AweMultitool 98 → 8 once the taxonomy had the tiers the trees
actually had; Multitool.Shared was clean at zero. NeversoftMultitool went 1,236 → 860 → 692 → 528 →
474 and **stopped there because what remains is structural, not taxonomic**. Two hundred times BMT's
residue against half its dependency count is a difference in kind.

### One attempt made it worse, and that is recorded rather than discarded

The third policy split `Mesh/Conversion` — 237 files holding both the neutral `ModelDocument`
vocabulary and the exporters that consume it — into writers and vocabulary **by filename**
(`*Writer`, `*Exporter`, `*Export`). That took 860 crossings to **1,950**. The heuristic was wrong in
both directions: 194 files classified as vocabulary in fact read platform data, and `BlendModelExporter`
— a writer by name — depends on nothing above the primitive tier. The count is kept here because
"tune until the number falls" is the failure mode this page exists to resist.

### What the code said about itself, versus what I assumed

Every correction after that was justified from the files' own summaries before it was measured, so
the drop from 860 to 474 is not the product of fitting:

- **`ArchiveAssetSource` and `FileSystemAssetSource` are subclasses of `AssetSource`**, which was
  already primitive, and `ArchiveAssetBackend` is the shared entry table they hold. Classifying a
  base class as primitive and its implementations as dispatch was my error, not the tree's.
- **Seven compression and sample codecs** — ERZ, GBA BIOS LZ77 and RLE, two GBC codecs, Zodiac
  halfword RLE, Nitro IMA-ADPCM — are primitives wherever they are filed. Applied to all seven, not
  only the one whose misplacement had surfaced as a crossing.
- **Three Nds files are audio formats** ("Nitro SDK STRM streamed audio", "SWAV wave") that happen to
  sit under a platform directory, exactly as the codecs did.
- **`Mesh/Detection` is dispatch.** `MeshTypeDetector` decides what kind a file is and `MeshFileRoute`
  "maps onto routes for the conversion" — deciding and routing is what this policy's top tier means.

### The `Mesh/Conversion` split, computed instead of guessed

Replacing the filename heuristic with a structural criterion — *a file is vocabulary only if every
file it depends on is also vocabulary* — and computing it as a fixed point by pinning the directory
at one rank, reading back which files reach upward, demoting them and re-measuring:

| Round | Vocabulary | Consumers | Crossings |
| ---: | ---: | ---: | ---: |
| 1 | 136 | 101 | 480 |
| 2 | 123 | 114 | 468 |
| 3 | 118 | 119 | **466** |
| 4 | 117 | 120 | 472 — fixed point |

**The fixed point is not the minimum.** Round 3 is two crossings lower, but it is not closed:
demoting a file turns every edge *into* it from below into a new crossing, so the count can rise as
the classification becomes correct. Stopping at 466 would have been choosing the smaller number over
the closed one.

### Four entanglements, and one of them is provably unrankable

| Entanglement | File pairs | What it is |
| --- | ---: | --- |
| Model-document | 38 | `Mesh/Conversion` holds types platform readers *produce* which also consume those same readers. The closure demoted 19 files and could not separate the rest. |
| Animation-in-mesh | 35 | Animation data lives inside the platform mesh files, so the `Animation` category reads `Mesh/Psx`, `Mesh/Ps2Scene`, `Mesh/N64` and `Mesh/Nds` directly instead of being handed a decoded timeline. |
| Residue | 33 | Individually dispositioned: `QbKeyCrossRef` scanning archives, `CutArchive` reading `Qb`, `BonArchive` reaching a PVR decoder, and similar. |
| Carver | 14 | **No rank exists.** See below. |

`GbaLevelCarver` and `N64AssetCarver` are consumed by `ArchiveFileSystem` and `ArchiveTypeDetector`,
which are container-tier, so neither can rank above container. Both also "carve a ROM into
individual **typed** assets", so both depend on the platform readers that define those types and must
rank above them. **Their ceiling is below their floor.** Every position was measured: at container
they produce 114 upward crossings, at dispatch they produce the downward ones from their own
consumers. This is not a classification that has not been found yet; it is a file that a total order
cannot place, which is the sharpest statement of why this tree differs from the other three.

### A tool defect this measurement found

Writing 119 allowances from a 472-crossing report left **two crossings still red**. The cause was in
`LayeringChecks.Judge`: the violation key was built from the *node* pair, so a crossing into a type
declared across several files — 51 of NMT's 7,279 types are partial — collapsed into one record
naming only the ordinal-first file. `QbKeyCrossRef → WadArchive` is judged against both
`WadArchive.cs` and `WadArchive.LanguageIndexes.cs`, but only the second was ever named, so a ledger
written from the report was **silently incomplete while the gate reported the count as covered**.

Fixed by putting the file pair in the key. Two regression cases pin it — one that the crossing names
every declaring file, one that an allowance for one half leaves the other half red — and both fail
if the key is reverted. BethesdaMultitool (0 violations, 30 permitted), AweMultitool (0, 8) and
Multitool.Shared (0 of 497) were re-run against the corrected reporting and are unchanged; NMT's
true count is **474**, not 472, and its ledger now closes in one pass.

### Ratchet

0 violations, 474 permitted by 120 allowances, exit 0. Removing one allowance gives 2 violations and
**exit 1**, verified.

## Measured: Multitool.Shared

Policy: [`shared-layering.json`](../src/Slfx77.Multitool.DevTools/policies/shared-layering.json). Core
is the general layer; `Media/Audio`, `Media/Images` and `Media/Models` are peers of one media-category
layer with `isolatePeers`.

**124 files classified, 0 unclassified, 497 dependencies judged, 0 violations, 0 allowances.** The
three media categories genuinely do not cross-depend and nothing in Core reaches Media.

That clean result is only meaningful because it can go red: reversing the declared order produces
`layer-order` violations and exit 1, starting at `Media/Audio/WaveExporter.cs` depending on
`Core/Media/IAudioSource.cs`. The policy is not vacuous.

## Commands

```powershell
multitool-dev inventory --root . --policy TestOutput\pending-layering\shared-source-policy.json --out TestOutput\pending-layering\inventory-v1
multitool-dev layering --layers src\Slfx77.Multitool.DevTools\policies\shared-layering.json --inventory TestOutput\pending-layering\inventory-v1\inventory.json --out TestOutput\pending-layering\shared-layering-v1.json

multitool-dev inventory --root ..\BethesdaMultitool --policy src\Slfx77.Multitool.DevTools\policies\bethesda-source.json --out TestOutput\pending-layering\bmt-inventory-v1
multitool-dev layering --layers src\Slfx77.Multitool.DevTools\policies\bethesda-layering.json --inventory TestOutput\pending-layering\bmt-inventory-v1\inventory.json --out TestOutput\pending-layering\bmt-layering-v1.json

multitool-dev inventory --root ..\NeversoftMultitool --policy TestOutput\pending-layering\nmt-source-policy.json --out TestOutput\pending-layering\nmt-inventory-v1
multitool-dev layering --layers src\Slfx77.Multitool.DevTools\policies\neversoft-layering.json --inventory TestOutput\pending-layering\nmt-inventory-v1\inventory.json --out TestOutput\pending-layering\nmt-final.json

multitool-dev inventory --root ..\OTWINRe --policy TestOutput\pending-layering\otv-source-policy.json --out TestOutput\pending-layering\otv-inventory-v1
multitool-dev layering --layers src\Slfx77.Multitool.DevTools\policies\oregon-layering.json --inventory TestOutput\pending-layering\otv-inventory-v1\inventory.json --out TestOutput\pending-layering\otv-final.json
```

Receipts are under `TestOutput/pending-layering/`, including every intermediate draft policy, so the
296 → 16 → 33 → 7 path above is reproducible rather than asserted, and likewise
NeversoftMultitool's 1,236 → 860 → 1,950 → 692 → 528 → 474 — including the attempt that made it
worse.

## Not done here

- The seven crossings are recorded, not repaired. Each is an inversion or an owner question, and
  M2.3's own acceptance is unchanged parser/export behavior, which needs a BMT suite run that the
  standing rule forbids taking unfiltered.
- **Every consumer now has a policy** — BethesdaMultitool, AweMultitool, NeversoftMultitool,
  OregonTrailViewer and Multitool.Shared. OTV was taken here rather than deferred to its Phase 4.4
  cutover because NMT's result needed a fourth measurement to be interpretable: one tree that does
  not layer is an outlier only if the others do.
- **NeversoftMultitool's 120 dispositioned file pairs are recorded, not repaired.** Fourteen of them
  cannot be repaired by classification at all - the carvers have no valid rank - so closing them
  means moving code, which is a cutover decision rather than an M2.3 one.
- The shared policy covers `Core` and `Media` only. `WinUI` and `WinUI.Direct3D12` are Windows-only
  evaluations and are left for the Phase 4 prerequisite that gives `WinUI.Direct3D12` a test project.
