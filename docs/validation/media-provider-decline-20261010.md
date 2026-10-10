# Shared final media provider decline

October 10, 2026. Source `4c82ead955fc1181f6529672ef3e176ae52e6177`; actual parent `7dd93f574c8cae337c9e40338141e4e131935fd9`.

The chain now distinguishes final null-only decline, including an empty chain, with a sealed `MediaDecoderProvidersDeclinedException : NotSupportedException`. Existing text and base catches remain; provider-thrown failures retain identity and stop traversal. Ownership, cancellation, decoder/input retirement and retry carriers are unchanged. The marker does not establish why providers declined or which tools are absent.

Full affected Media test-project build: 687 warnings, zero errors, 97.54s. Focused actual chain/session/audio-opening/cached-poster tests: 45 passed, zero failures/skips, 9.63s runner time. All 19 frozen inputs match. Five scoped findings are inherited: chain S3267 at line28; test S5034 at lines51/83/272 and S6966 at line86. Exact original statements match the applied baseline (current line272 maps to baseline164); zero introduced findings and zero diagnostics in the new exception file. These findings remain visible and were not repaired or rebuilt. Local CA1032/RCS1194 annotations document restricted construction and no formatter serialization. [Machine receipt](media-provider-decline-20261010.json) contains exact source/blob/payload hashes, commands, selections and verified gzip logs.

Provider traversal and cleanup bounds remain; the marker adds constant storage. No performance claim. NMT recorded/working Shared stays clean at `b027c8e2`; no consumer adoption, GUI/native playback, codec fidelity or clean-release evidence is inferred. Inherited warnings, late-native recovery, ffmpeg-only/no-ffprobe, source/retirement and full M1-M6/TB1-TB6/platform/quality/release acceptance remain open.

NMT fallback remains an ignored draft, unclaimed and unapplied; no consumer pin changes. Initial-factory fallback and late-native decline/retirement require separate integration and focused acceptance.
