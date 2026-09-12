# Repacker baseline (M2.6)

M2.6 is "recovery/repacker parity: preserve baseline/donor ordering and existing conversion paths."
Parity needs something to be at parity *with*, and `Core/Repack/**` — 2,033 lines across 14 files,
reached from a GUI tab and a CLI command — had **zero tests**. This freezes what it does today, before
anything changes it.

## What was frozen

Fixture: `Sample/Builds/Fallout - New Vegas (2010-8-22, X360 - Final)`, the complete retail Xbox 360
installation (4.8 G: `default.xex`, five BSAs totalling 4.1 G, a 246 MB console master, one BIK, 154
XMA, `final_master_xml.dat`, `Fallout.ini`). Driven through the shipped `repack` CLI, output into
`TestOutput/`; the corpus is baseline and was not touched. Artifact:
`BethesdaMultitool/docs/repack-baseline-2026-09-12.json` — relative path, sha256 and byte length for
every emitted file, per phase, plus the counts each run reported.

| Phase | Files | Bytes | Note |
| --- | --- | --- | --- |
| `menus-nodonor` | 42 | 2,665,049 | Console interface only |
| `menus-donor` | 126 | 2,702,680 | Plus PC donor backfill — the baseline/donor ordering the row names |
| `esp` | 1 | 20,001 | **Emits no plugin at all.** The one file is the INI phase's output |
| `esm` | 2 | 252,297,303 | 246 MB console master converted to PC byte order |
| `video` | 2 | 353,321,853 | BIK passthrough |
| `bsa-misc` | 2 | 1,667,409 | Extract, convert and repack, bounded to the smallest archive |
| `music` | 155 | 432,267,123 | 154 XMA to MP3 through ffmpeg 8.1.2 |

The phases run in a fixed order — video, music, BSA, menus, ESM, ESP, INI — and each is separately
toggleable, which is what let the expensive ones be bounded rather than skipped.

### Determinism, checked before trusting the hashes

A hash oracle is worthless against a non-deterministic producer. The `menus-donor` phase was run twice
into separate trees: **126 files, byte-identical**, so the artifact is a usable oracle rather than a
snapshot of one run's luck.

### Limits, stated rather than implied

- **Full emission order is not observable.** `MenuProcessor` reports progress on every tenth file, and
  the CLI's verbose printer shows `CurrentItem` and never `Message`. Content hashes are therefore the
  oracle. They subsume order wherever order changes output — including which source wins a contested
  menu path, which is exactly the donor question — but a pure reordering with identical bytes would
  not be caught. That a zero-test component cannot say which file it wrote is itself recorded here.
- **Four of the five BSAs are not captured.** Only `Fallout - Misc.bsa` (1.6 MB) is; the other four are
  4.1 G of extract-convert-repack. BSA coverage is one archive, not the set.
- **Music hashes are bound to the recorded ffmpeg build**, not to this code alone.
- The INI phase has no CLI toggle, so every captured phase also emits `Fallout_default.ini`.

## What the freeze found: the ESP phase converts nothing, and says it succeeded

The retail console build's only plugin, `update.esp`, is **absent from every converted build**, and the
run reports `Conversion Complete`.

Three things compound:

1. **`Data/FalloutNV.esm` begins `4SET`** — `TES4` with its bytes reversed, a console master — while
   **`Data/update.esp` begins `TES4`** with a little-endian length. The retail disc ships an
   already-PC-format plugin beside a console-format master.
2. **`EsmProcessor` has no endianness guard.** `EsmConvertCommand` checks `header.IsBigEndian` and
   refuses before constructing `EsmConverter`; the repacker constructs the same converter directly and
   byte-swaps unconditionally. On a trivial PC-format plugin that silently produces *console-endian*
   output and counts it as converted — measured: 42 bytes in as `TES4`, 42 bytes out as `4SET`. On the
   real `update.esp` the swap fails partway and throws.
3. **The failure is invisible twice over.** `EsmProcessor` catches the exception into a progress
   `Message`, which the CLI never prints; and `RepackerService.RepackAsync` sets `Success = true` after
   the phases without consulting any of them, so a processor's own `Success = failed == 0` never
   reaches the result.

Disposition: **fix-required**, not fixed here. The fix is well defined — apply the same `IsBigEndian`
check the other caller already has, carry an already-PC-format plugin through unchanged, and propagate
per-phase failure into `RepackResult` — but M2.6's acceptance is unchanged conversion behavior against
these fixtures, and the baseline that makes "unchanged" checkable is what this increment delivers.

## First tests for `Core/Repack/**`

Eight cases in `tests/BethesdaMultitool.Tests/Core/Repack/RepackerBaselineTests.cs`. Three run
everywhere; five carry the real-asset guard because a repacker parity oracle cannot be synthesised.

| Case | Gate | What it holds |
| --- | --- | --- |
| `AnAlreadyPcFormatPluginIsSwappedIntoConsoleFormat_FrozenDefectNotATarget` | always | The root cause, synthetically: `TES4` in, `4SET` out, reported as converted |
| `AConsoleFormatPluginConvertsToPcFormat_WhichIsTheControl` | always | The control — without it "wrong output" could just mean the path never works |
| `ValidationRejectsAFolderMissingEitherRequiredFile` | always | Both source preconditions, separately |
| `TheRetailConsoleMasterIsBigEndianAndItsPluginIsNot` | Bucket B | The premise the defect cases stand on |
| `TheRetailPluginIsDroppedAndTheRunStillReportsSuccess_FrozenDefectNotATarget` | Bucket B | The retail symptom and the false green |
| `APhaseMatchesItsFrozenBaselineByteForByte` ×3 | Bucket B | `menus-nodonor`, `esp`, `bsa-misc` re-derived and compared against the artifact |

The two `_FrozenDefectNotATarget` cases assert the defect **as found**, and say in their own text that
they must be inverted when it is fixed rather than deleted. That is how the fix becomes visible instead
of merely turning a red test green.

Two synthetic stand-ins for the retail throw were tried and **rejected by measurement**: a small
PC-format plugin is silently swapped rather than rejected, and a record length declared far past the
end of the file is tolerated. Only the real `update.esp` reproduces it, so that case takes the guard.

`RUN_BUCKET_B=1 bmt-test.ps1 -FilterClass ...RepackerBaselineTests`: **8 passed, 0 failed, 0 skipped**,
1.4 s. Without the guard: 3 passed, 5 skipped.

## Not done here

- The ESP defect is recorded, not repaired.
- The four large BSAs, and any donor variant other than the one PC installation present, are uncaptured.
- Nothing pins emission *order* independently of content; that would need a second reader of
  `final_master_xml.dat` written as a frozen independent oracle.
