# PCM16 block sampler-loop writer - source checkpoint

Status: **ANALYZER CORRECTION - CURRENT SOURCE UNBUILT / UNEXECUTED**. Historical qualification R1 compiled Media with Full analyzers: 208 warnings / 0 errors in 12.65 s and guards passed. Its source-quality gate failed on the sole new S3236 at WaveExporter.cs(316,65); the test-project build, focused 43 cases and binding did not run. That evidence remains historical and unchanged. Only canonical Shared source/note/M6 are corrected here; no workload ran for this correction.

The additional WaveExporter.WritePcm16Blocks overload takes a required declared frame count before blocks and an explicit nullable Pcm16WaveLoop; only the cancellation token is optional. The original signature remains. New calls use `WritePcm16Blocks(output, rate, channels, frames, blocks, loop, token)`; use explicit null for known-count nonloop output. The six required arguments avoid adding ambiguity to existing five-argument default-token calls.

Both overloads use one streaming core and the existing header/sample serializer. The array and block paths share the extracted original inclusive-loop validator and literal 68-byte smpl serializer. Source comparison confirms the loop-validation block and sampler statements are unchanged apart from the sampler rate parameter. Pcm16WaveLoop.cs is unchanged.

Declared loop, nonnegative count, PCM fields and complete RIFF extent are validated before obtaining an enumerator or writing output. This is declared-metadata preflight, not prevalidation of future producer content. Actual EOF must match the count during one pass: an excessive block is rejected before its write, short EOF fails after the previously consumed blocks, and partial-frame blocks retain the existing rejection policy. No count pass or full PCM buffer is introduced.

After exact EOF, the sampler chunk is appended, data length excludes its bytes, RIFF length includes them, and the original header is patched at its incoming position before returning to the final output end. Literal loop metadata does not generate repeated samples. Existing synchronous backpressure, at-most-64-KiB sample writes, cancellation boundaries, enumerator disposal, output flushing, borrowed stream ownership and first-failure preservation remain. Failed partial output belongs to the caller's existing staged owner.

Working memory remains bounded serialization state plus fixed loop/count scalars; producer buffers and destination storage are external. Total work is O(sample words + block count). The original unknown-length API retains its RIFF policy. Array convenience APIs retain their existing Array.MaxLength byte cap; this change does not broaden those contracts.

The new focused source declares **20 cases / 11 methods**, all unrun. It includes independent literal stereo RIFF/smpl words and the 1024-Hz rounded period 976563 ns; reused-buffer backpressure and prefix/end-position checks; exact array byte parity with/without loops; malformed loop/count and RIFF preflight; short/long producers; late partial frames; cancellation; independent iterator/flush cleanup failures preserving the original error; writer failure/ownership; the old default-token call; and actual existing staged-owner preservation/cleanup.

Future affected unchanged suites are Pcm16BlockWaveExporterTests and ExactPcm16WaveExporterTests (23 cases / 17 methods); with the new tests the source inventory totals 43 cases / 28 methods. These are declaration counts, not discovery or execution. The prepared qualification scope remains exactly 43 cases / 28 methods; no broad/native/corpus cohort is included.

The correction replaces the caller-info guard with an explicit `frames < 0` comparison and `ArgumentOutOfRangeException(nameof(sampleFrames))`. It retains the public parameter name and eager rejection before loop validation, enumeration or output. Tests and assertions are unchanged. The [scoped M6](complexity/pcm16-loop-block-writer-20261020.json) refreshes the changed core callable, following ranges and raw source hash, and records the original R1 failure. Compilation, analyzer acceptance, tests and source/PDB binding for the corrected source remain unestablished.

Raw source SHA-256:

| Source | SHA-256 |
| --- | --- |
| src/Slfx77.Multitool.Media/Audio/WaveExporter.cs | e82cd8dc299c731acb8214cd0e9532f5acf9684f38c0175c12fe692e1e6efb6d |
| tests/Slfx77.Multitool.Core.Tests/Pcm16LoopBlockWaveExporterTests.cs | 951634cd16e273f8b4bd765d49d005443aec74c8e9233aff2917e046f9e066f3 |


## Actual portable qualification

The source-only status above records the earlier checkpoints. Retained-product R3 now qualifies this exact portable slice at Shared `3d79c32fbeb7cee01ae9fde4e26ecf9de66f84f6`, seal `b595cbfbbb19bdc68523bad0c4f769667e4b83c9948e6cc61868b98c508a1314`: **43/43 cases across 28 methods**, zero failures/skips, in the runner's displayed **1.423 s**. The process exited normally and its lease was released. Passive binding accepted **four unique source documents / five occurrences** against the actual retained producer, deployed and executed PE/PDB pairs.

R3 performed **no rebuild and produced no newly compiled PE/PDB pairs**. It reused actual R2 Media Full (**207 warnings / 0 errors / 13.64 s**, zero changed-source warnings, accepted) and Core.Tests Full (**324 warnings / 0 errors / 51.70 s**, compilation/guards passed, original source-quality false). The Media duration is the actual log's `Time Elapsed 00:00:13.64`. Binding receipt fields naming "new" pairs mean newly bound retained pairs, not fresh R3 compilation.

The exact test exceptions are xUnit1051 at `Pcm16LoopBlockWaveExporterTests.cs:250:25`, protecting the old five-argument untyped `default` call over synchronous empty input, and S3877 at `331:60`, intentionally injecting an independent enumerator Dispose failure to verify first-error preservation through both cleanup attempts. Both bind unchanged test SHA-256 `951634cd16e273f8b4bd765d49d005443aec74c8e9233aff2917e046f9e066f3`. **Raw 2 / actionable 0 / exceptions 2** remains explicit: final `sourceQualityAccepted=false`, `sourceQualityAcceptedWithExceptions=true`, and `overallQualificationAccepted=true`. This does not clear total build warnings.

Original R1 failure evidence and R2 test quality=false remain immutable. The preliminary R3 case receipt remains functional-only, with identity/overall/accepted false; the separate final binding receipt establishes identity and overall acceptance with the exact exceptions. Receipt references, hashes, raw flags and limits are in [the compact qualification result](validation/pcm16-loop-block-qualification-20261020.json). Core, Media.Processing and SharpGLTF remain retained dependencies. No consumer pin/adoption, N64 sampler-loop route, loop playback, native/GUI or broader release qualification is claimed. This result append does not replay the historical source guard or modify its receipts.
