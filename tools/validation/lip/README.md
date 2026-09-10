# Private LIP corpus verification

`inspect_corpus.py` is an original, dependency-free Python 3.10+ byte decoder
for the verified Fallout 3/New Vegas revision-one compressed little-endian
LIP profile. It creates an independent manifest for differential checks of
Bethesda Multitool's C# decoder. No game assets or engine code are included.

```text
python tools/validation/lip/inspect_corpus.py --root <research-root> --directory <explicit-lip-folder> --output <manifest.json>
```

Repeat `--directory` to include additional explicit folders. All directories
must be within `--root`. The script skips symlinks and junctions, bounds input
and decoded sizes, and returns nonzero if any file is rejected. Each successful
entry records the relative path, SHA-256, header values, expanded byte count,
frame count, signed starting frame, fixed 33-column width and sample extrema.
It does not assign audio timestamps or render facial morphs.

To compare the exact files with Bethesda Multitool, set `BMT_LIP_CORPUS_ROOT`
to the same root and `BMT_LIP_CORPUS_MANIFESTS` to one or more manifest paths
separated by semicolons, then select
`BethesdaMultitool.Tests.Core.Media.Audio.Lip.LipCorpusTests` in that app's
test runner. The test explicitly skips when inputs are not supplied and
rejects empty manifests. Keep manifests, private fixtures and reports in
ignored `TestOutput/`; publish only authored tooling and synthetic tests.

The format research and private evidence hashes are documented in Bethesda
Multitool's `docs/formats/lip-fo3-fnv.md`. The initial independent check covered
19,224 FO3 and 181 FNV files; these are coverage observations, not a claim of
support for every platform or later Bethesda LIP revision.

`inspect_pair.py` accepts one explicit same-directory, same-stem LIP/audio pair,
plus an optional source archive to hash. It requires `ffprobe` and `ffmpeg` on
PATH, bounds encoded inputs and decoded audio, and writes only hashes, metadata,
PCM sample counts/RMS windows and track-activity statistics. It refuses existing
output paths and never derives an audio origin from file duration.

```text
python tools/validation/lip/inspect_pair.py --lip <voice.lip> --audio <voice.ogg> --source-archive <voices.bsa> --output <new-report.json>
```

The source-dependent native clock and the remaining mapping limits are recorded
in `docs/m5-lip-clock-binding.md`; generated reports and private inputs stay ignored.
