# Explicit TRI/EGM pair verification

`inspect_pairs.py` is an original Python 3.10+ checker based on the public
[FaceGen layout](https://facegen.com/dl/sdk/doc/manual/fileformats.html).
It records source hashes, the full V+K domain, original geometry-basis key,
family counts and per-mode packed-byte hashes/nonzero statistics.

```text
python tools/validation/egm/inspect_pairs.py --directory <explicit-head-fixture-directory> --output <private-manifest.json>
```

The tool reads only immediate ordinary `.tri` files and their explicit `.egm`
siblings. It skips linked entries, bounds encoded reads, rejects missing pairs
and returns nonzero on any failure. Output includes private directory and file
names; keep manifests and fixtures in ignored `TestOutput/`. No game assets,
vendor code or engine implementation are distributed.

It verifies EGM framing and paired domain counts; the strict C# TRI reader
separately verifies complete TRI layout. Source and mode hashes permit exact
comparisons in opt-in tests. These observations do not prove which actor
coefficient profile owns a basis, establish phoneme aliases or validate
rendered/audio-synchronized animation.
