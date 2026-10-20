# PCM16 block sampler-loop writer - source checkpoint

Status: **SOURCE ONLY - UNBUILT / UNEXECUTED**. Only canonical Shared changes; pinned consumers and the active NMT qualification remain unchanged. No SDK, discovery, test, native, payload/corpus or resource workload ran.

The additional WaveExporter.WritePcm16Blocks overload takes a required declared frame count before blocks and an explicit nullable Pcm16WaveLoop; only the cancellation token is optional. The original signature remains. New calls use `WritePcm16Blocks(output, rate, channels, frames, blocks, loop, token)`; use explicit null for known-count nonloop output. The six required arguments avoid adding ambiguity to existing five-argument default-token calls.

Both overloads use one streaming core and the existing header/sample serializer. The array and block paths share the extracted original inclusive-loop validator and literal 68-byte smpl serializer. Source comparison confirms the loop-validation block and sampler statements are unchanged apart from the sampler rate parameter. Pcm16WaveLoop.cs is unchanged.

Declared loop, nonnegative count, PCM fields and complete RIFF extent are validated before obtaining an enumerator or writing output. This is declared-metadata preflight, not prevalidation of future producer content. Actual EOF must match the count during one pass: an excessive block is rejected before its write, short EOF fails after the previously consumed blocks, and partial-frame blocks retain the existing rejection policy. No count pass or full PCM buffer is introduced.

After exact EOF, the sampler chunk is appended, data length excludes its bytes, RIFF length includes them, and the original header is patched at its incoming position before returning to the final output end. Literal loop metadata does not generate repeated samples. Existing synchronous backpressure, at-most-64-KiB sample writes, cancellation boundaries, enumerator disposal, output flushing, borrowed stream ownership and first-failure preservation remain. Failed partial output belongs to the caller's existing staged owner.

Working memory remains bounded serialization state plus fixed loop/count scalars; producer buffers and destination storage are external. Total work is O(sample words + block count). The original unknown-length API retains its RIFF policy. Array convenience APIs retain their existing Array.MaxLength byte cap; this change does not broaden those contracts.

The new focused source declares **20 cases / 11 methods**, all unrun. It includes independent literal stereo RIFF/smpl words and the 1024-Hz rounded period 976563 ns; reused-buffer backpressure and prefix/end-position checks; exact array byte parity with/without loops; malformed loop/count and RIFF preflight; short/long producers; late partial frames; cancellation; independent iterator/flush cleanup failures preserving the original error; writer failure/ownership; the old default-token call; and actual existing staged-owner preservation/cleanup.

Future affected unchanged suites are Pcm16BlockWaveExporterTests and ExactPcm16WaveExporterTests (23 cases / 17 methods); with the new tests the source inventory totals 43 cases / 28 methods. These are declaration counts, not discovery or execution. No broad/native/corpus cohort or runner is prepared.

Both authored C# files have zero tree-sitter ERROR/missing nodes; scoped git diff --check passes. Compilation, analyzers, tests and source/PDB binding remain unestablished. The [scoped M6](complexity/pcm16-loop-block-writer-20261020.json) records only changed/new callables, exact raw hashes/ranges and the two extraction checks.

Raw source SHA-256:

| Source | SHA-256 |
| --- | --- |
| src/Slfx77.Multitool.Media/Audio/WaveExporter.cs | 52969b03a11fcfe49e52bbe26893bd1e20603eee91711e15576eda3609a5109f |
| tests/Slfx77.Multitool.Core.Tests/Pcm16LoopBlockWaveExporterTests.cs | 951634cd16e273f8b4bd765d49d005443aec74c8e9233aff2917e046f9e066f3 |
