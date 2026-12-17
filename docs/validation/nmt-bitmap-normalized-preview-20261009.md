# NMT normalized Bitmap preview - October 9, 2026

NMT runtime **90020bf8** pins Shared **43c2fd03**. Bitmap preview and thumbnails now use one Shared opaque RGB-to-RGBA implementation. Original RGBA retains its alpha. Preview normalization runs on the existing bounded worker; original source, focus, width and cancellation guards remain. Decoders, first-frame exports, checked conversion and CLI contracts are unchanged.

Shared's **17 pixel cases** and NMT's **20 bitmap/composition cases** pass. Full coherent Shared build **687 warnings/0 errors**; final test-only **254/0**. NMT Full portable **1364/0** (367.933s), Windows **983/0** (277.235s); four source and24lock hashes match, no new changed-line findings. Existing diagnostics and dependency debt remain.

**Five actual native GUI checks pass** on two independently authored520-byte BMR fixtures. Channel selection, retained checks/focus/search/List/Thumbnail/zoom, manual-width debounce16→8→16, source replacement and normal shutdown pass. Exit0, empty stderr, preferences restored and unchanged/exclusive inputs verified. The actual16x16 Alpha capture is uniformly opaque white and was inspected after shutdown:

![Actual synthetic Bitmap Alpha preview](../../../NeversoftMultitool/TestOutput/bitmap-channels-20261009/bitmap-gui-opaque-alpha.png)

The [machine receipt](nmt-bitmap-normalized-preview-20261009.json) identifies committed source, six payload hashes, source-hashed callable reviews and all attempts. Earlier unsupported test-report switches stopped before execution; a test-only wrong assertion overload caused CS1739, and a size-assertion warning was repaired. These failures remain recorded. The prepared four-pixel replacement could not form its default512-wide BMR row; it was never launched. A separate valid256-pixel fixture corrected the check without changing decoding.

This qualifies the synthetic opaque preview; actual nonopaque GUI pixels, nonzero pan, real-game fidelity, forced faults, full migration and platform/release gates remain open. The next manual GIF adapter is still unapplied. No corpus/payload copies or exports were made. Automatic approval rejected cleanup before execution: prior315,924,459byte probe output and751,970byte published mailbox draft remain, with no bypass. Four original staged deletions and unrelated changes are preserved.
