# Explicit TRI corpus verification

This original Python 3.10+ tool independently checks the observed FNV
little-endian FRTRI003 subset. It uses the public
[FaceGen layout](https://facegen.com/dl/sdk/doc/manual/fileformats.html) and
includes no vendor implementation, game assets or engine code.

```text
python tools/validation/tri/inspect_corpus.py --directory <explicit-extracted-mesh-directory> --output <private-manifest.json>
```

Repeat `--directory` for additional explicit inputs. Symlinks/junctions are
skipped; an empty selection or rejected file produces a nonzero exit status.
The deterministic manifest records absolute private source paths, hashes,
scale/nonzero delta counts and statistical target ranges. Keep it in ignored
`TestOutput/`. Vertex/surface labels are explicitly outside this corpus probe;
the C# reader covers those documented sections with synthetic fixtures.

To compare the C# reader, set `RUN_BUCKET_B=1` and `BMT_TRI_CORPUS_MANIFEST`
to the generated manifest, then select `TriCorpusTests` in Bethesda Multitool's
test runner. `BMT_TRI_NIF_ROOT` separately selects an explicit directory with
the known FNV `headhuman` and `eyelefthuman` NIF/TRI pairs for block binding
checks. Missing explicit input configuration reports a skipped test; a
configured missing or mismatched fixture fails.

This verifies stored format and selected geometry correspondence. It does
not establish actor-specific shape statistics, phoneme aliases, audio origin
or rendered animation parity.

## Standalone binary acceptance

The sibling `tools/validation/tri-published-smoke.py` needs Python 3.10+ and
an explicit built or published application; it generates only synthetic
fixtures and performs no build or game-data discovery.

```text
python tools/validation/tri-published-smoke.py --binary <app-or-dll> --output <artifact-parent>
```

Seventeen actual CLI commands cover minimal input, both morph families,
quads, UV alternatives, labels and malformed framing/counts/indices/values.
Windows child processes are hidden, and bare `tri` routing is tested without
the compatibility GUI flag. Each run creates a unique directory containing
fixtures, stdout/stderr and `report.json`, including executable/managed-payload
SHA-256 and per-case output hashes. Any failed assertion or timeout returns
nonzero. Printed JSON identifies the report for automated Windows/Linux runs.
