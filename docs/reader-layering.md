# Reader layering (M2.3)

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
```

Receipts are under `TestOutput/pending-layering/`, including every intermediate draft policy, so the
296 → 16 → 33 → 7 path above is reproducible rather than asserted.

## Not done here

- The seven crossings are recorded, not repaired. Each is an inversion or an owner question, and
  M2.3's own acceptance is unchanged parser/export behavior, which needs a BMT suite run that the
  standing rule forbids taking unfiltered.
- NeversoftMultitool, AweMultitool and OregonTrailViewer have no layering policy yet. The tool is
  repository-agnostic and each needs its own census; BMT was taken first because it is by far the
  largest reader tree.
- The shared policy covers `Core` and `Media` only. `WinUI` and `WinUI.Direct3D12` are Windows-only
  evaluations and are left for the Phase 4 prerequisite that gives `WinUI.Direct3D12` a test project.
