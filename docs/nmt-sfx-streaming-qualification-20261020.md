# NMT SFX streaming qualification — October 20, 2026

**Portable SFX qualification passed: 88/88 cases across 46 methods. Native Audio acceptance remains NOT_RUN.**

Source: NMT `cfa4b084239f0758cd28f66adc358a28e08060e4`, exact Shared submodule `15d3458e67a4feb407f10175684ff40049069606`. The sealed input manifest is `1d21b09bab7c0576498f985e80581fdaee151540c7a9ca0c461c8c7f1206a0ab`. The application and test-project builds used `Release`, `net10.0`, `AnalyzerProfile=Full`, and `BuildProjectReferences=false` with guarded existing restore inputs.

| Actual phase | Result | Warnings / errors | Build log elapsed |
|---|---|---|---|
| Portable application | Passed; post-build guards matched | 315 / 0 | 2m 13.02s |
| Portable test project | Passed; post-build guards matched | 632 / 0 | 1m 54.31s |
| Selected tests | 88 passed; 0 failed; 0 skipped | 46 methods, 7 classes | 2s 168ms reported test duration |

Both builds recorded zero findings in the changed source files. Existing warnings, including package vulnerability-feed lookup failures, remain visible in the retained logs; this does not clear diagnostic debt. Ten corpus-dependent methods were explicitly omitted from this cohort.

The accepted passive binding matches nine authored documents at eleven occurrences: two runtime documents in producer/deployed NMT payloads and seven test documents. It binds three new physical PE/PDB pairs and eight retained Shared producer/deployment pairs across five runtime identities. The executed test payload matches the bound payload, and the test process ended with its build lease released. The binder did not load the inspected assemblies.

## Native Audio remains open

| Attempt | Actual result |
|---|---|
| Probe R4 | Evaluation failed with `NETSDK1004`: the missing `AnalyzerProfile=Full` selected nonexistent `obj/development/project.assets.json`. No probe build or native run began. |
| Probe R5 | SDK evaluation exited 0 after supplying the Full profile, but the admission guard rejected duplicate RID-empty / `win-x64` producer paths for Shared WinUI and Direct3D12. No probe build or native run began. |

Both rejected evaluation receipts record their SDK process absent and lease released. Their original output is preserved. The nine planned native Audio cases executed zero times; the explicit-reference correction evaluated in R5 is not qualified by these failures.

## Preservation and limits

The accepted build and final binding guards cover 98 source files, 25 locks, 33 restored inputs, 219 protected binary inputs, and the fixed 130-entry binary inventory. Only 11 application and 17 test/deployment output paths were permitted to regenerate. Application staging semantics, four inherited staged deletions, the Shared submodule index, and committed/index/working submodule pin were guarded. These are batch-recorded guarantees, not a later whole-workspace audit.

The protected Windows payload and its source binding remain historical evidence for NMT `935bf2f7ce4744db80f985a1fe56593ca6b4590d`. This batch does not establish a Windows build for `cfa4b084`, fresh Shared source qualification, GUI playback, clean recursive builds, or publish readiness. VAB waveform scans and archive-bank arrays remain separate work. No new visual capture, audio audition, or video was produced.

## Receipts

Paths below are relative to the canonical Shared checkout. The [machine-readable record](validation/nmt-sfx-streaming-qualification-20261020.json) includes the build-log hashes, guard counts, terminal process identity, exact native-attempt receipts, and scope limits.

| Receipt | SHA-256 |
|---|---|
| [qualification-freeze.json](../TestOutput/nmt-sfx-cue-streaming-20261020/qualification-r1/qualification-freeze.json) | `1d21b09bab7c0576498f985e80581fdaee151540c7a9ca0c461c8c7f1206a0ab` |
| [portable-runtime-build.log.json](../TestOutput/nmt-sfx-cue-streaming-20261020/qualification-r1/portable-runtime-build.log.json) | `386c3273daeb1d7a51e6a90756a204f5f9db6efb2abed307dfa73158a88a2529` |
| [portable-test-build.log.json](../TestOutput/nmt-sfx-cue-streaming-20261020/qualification-r1/portable-test-build.log.json) | `d850bcee0281debd61a59d01af2e1c47d03fbe4213721d48d39f62e9485ad662` |
| [case-result.json](../TestOutput/nmt-sfx-cue-streaming-20261020/qualification-r1/case-result.json) | `cda8ed080189427455b8c63ccbd1d9358b91226dba15273a96db01de5d06e2f4` |
| [cases.json](../TestOutput/nmt-sfx-cue-streaming-20261020/qualification-r1/cases.json) | `4065892049e162fc60746bbf09ecc156db82b1a8fa6e4235c2d55c20e2a302b5` |
| [source-correspondence.json](../TestOutput/nmt-sfx-cue-streaming-20261020/qualification-r1/source-correspondence.json) | `3298acb763ddb960f846bec398efd288f95dce80b8ad1891d8247daf8084d745` |
| [probe-r4 evaluation](../TestOutput/nmt-native-audio-retirement-20261020/probe-r4/evaluated-reference-check.json) | `fbd0f45339da46448a30dee1001204563b11d7b4058a06f5d6bd4b8b355937f5` |
| [probe-r5 evaluation](../TestOutput/nmt-native-audio-retirement-20261020/probe-r5/evaluated-reference-check.json) | `a81399ea6d09797f18fa699af8eac9ba430fdb5cc1ca611accb279ccb47276ae` |
