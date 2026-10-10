# Bounded headless native media admission

October 10, 2026. Source `7451d679e6ec9213db8c6f128ede115a12c0f037`.

The explicit Gallery command runs before Window construction and reuses native admission checks. The visible probe and its original schema remain available. Source-only review observed no concrete blocker; that review is separate from actual runtime evidence.

Actual hidden Admission01: 15/15 checks, completed/released, exit 0, no forced termination; 19 live MainWindowHandle samples all zero. Two generated fixtures (90,116 bytes) remained unchanged. Sampling does not enumerate hidden windows or exclude unsampled transient windows.

Initial Full Gallery: 950 warnings, zero errors, 214.37s; 47 unchanged inputs. Two introduced findings in the new runner were repaired: S108 report-reservation block became a using declaration; S6966 terminal output became an awaited write with explicit CancellationToken.None. Final Gallery-only Full: 299 warnings, zero errors, 91.73s; 47 frozen inputs and six reference binaries match; 49 proven inherited scoped findings and zero introduced. [Machine receipt](headless-media-admission-20261010.json) records actual EXE/DLL hashes, both fixture hashes, external HWND observation, deadline/exit/report evidence and verified compressed build logs. Runtime stdout/stderr stay at their original run location. Independent FFmpeg readback covered 88,200 PCM bytes and two RGB24 frames totaling 1,536 bytes. No payload copies were made.

Next is the ignored confirmed-cancellation-receipt draft, unclaimed and unapplied. Actual NMT codec/source/retirement acceptance and late-native provider-decline recovery remain open. This bounded admission check does not qualify full consumer playback, GUI, audio/tracks/seek/sizing or fidelity. M1-M6/TB1-TB6/platform/quality/release remains incomplete. Inherited staging/lock changes remain; this is not a clean-release qualification.
