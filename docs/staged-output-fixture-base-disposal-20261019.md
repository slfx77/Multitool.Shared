# Staged-output fixture base disposal

`StagedOutputTestStorage.DisposeAsync` now awaits `base.DisposeAsync()` after a successful real-output close and on its existing already-closed/unopened return path. The controlled close decision and the real output close still occur first. A failed attempt throws before base cleanup, leaves the same cursor retained, and preserves the existing close counter for an explicit retry. Repeated successful calls do not close the real output again or change deletion behavior.

This is a test-fixture correction for the actual CA2215 reported by the R1 Core build in `TestOutput/prepared-input-retirement-qualification-20261019/shared/portable-build.log`. Production source, assertions and test cases are unchanged. The existing six fixture-using methods in `OriginalAssetExportOperationTests` and `StagedStreamExportTests` cover ten literal cases and construct seven fixture instances; no mirrored tests were added.

The wrapper remains O(1) time and auxiliary space per call, excluding the existing callback, file close, base cleanup and async scheduling costs. Those external operations have no latency bound asserted here. The exact source and changed callable ranges are recorded in [the scoped review](complexity/staged-output-fixture-base-disposal-20261019.json).

This source candidate has not been built or executed. The `a4f4a914` review and R1 build/144-case/source-binding evidence remain historical evidence for their recorded bytes. Focused qualification must confirm the correction and existing retry assertions before this diagnostic is closed. No repository-wide quality or release completion is claimed.
