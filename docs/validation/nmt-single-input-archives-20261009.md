# Neversoft retained PRE, PKR and BON inputs

October 9, 2026. Application runtime **2649a00957bd63cb40acd2cf65b7dd01aeb81b1d**;
recorded and working Shared pin **09f6610ca10afb936c926e3ad578a0fbe92de201**.
This completes one archive component within the existing M1–M6/TB1–TB6 program.
Neversoft migration and release readiness remain open.

## Implementation

GUI and CLI listing/extraction now retain the original PRE, PKR or BON cursor,
using the same generalized input/child-lease adapter as ZIP. Shared owns input
references, bounded ranges and staged publication. The application retains format
grammar, output names, CRC rules and entry-boundary cancellation. Queued jobs
capture their child before source replacement; cursor access remains exclusive
through callbacks, and failed retirement remains reachable for retry.

Plain PRE and BON v3/v4 raw entries stream through 64 KiB copies. PKR uses one
64 KiB buffer, zlib decoding and incremental CRC. It retains the declared decoded
prefix, complete encoded-tail requirement, zero-prefix behavior and zlib-only
admission. Missing output parents still follow payload/CRC validation. Failed raw
entries preserve existing destinations and earlier successful outputs.

CLI banners, count nouns, verbose names, defaults, extension routes, cancellation
boundaries and exit codes remain. Archive inputs remain independent of Explore.
Compressed PRE extraction and BON v1 PVR decoding retain their existing adapters,
buffering and publication; this component does not qualify them as streaming.

## Acceptance

| Gate | Result |
| --- | --- |
| Full portable test build | 931 warnings, 0 errors; existing diagnostic debt remains |
| Full x64 Windows application build | 344 warnings, 0 errors |
| Changed-file diagnostics | None in either build |
| Focused tests | 83 passed, 0 failed; 3 explicit corpus cases unrun; includes 18 new streaming cases |
| Actual GUI | 13 checks passed: listing, retained handle, explicit destination, exact extraction, replaced-source release and source preservation |
| Normal shutdown | Exit 0, empty stderr; all three inputs released and unchanged |

The GUI used original THPS PSX `sprites.pre` (4 entries), original THPS2X Xbox
`newspapr.bon` (BON v3, 1 entry), and an independently authored PKR (2 stored/zlib
entries). Output bytes matched independently calculated hashes. PKR GUI evidence
is synthetic; it does not establish retail PKR corpus parity.

[Actual final Archive screenshot](../../../NeversoftMultitool/TestOutput/single-input-archives-20261009/archive-bon-extracted.png)
was reviewed. It shows completed BON extraction, not new model-rendering evidence.

The [machine-readable receipt](nmt-single-input-archives-20261009.json) identifies
14 committed source files, four built payloads, supporting test hashes, commands,
fixtures, outputs and the screenshot. An inherited `PkrArchiveTests.cs` difference
was used as recorded and remains uncommitted; this is not clean-checkout acceptance.
Four previously staged SampleGenerator deletions and unrelated application/peer
work remain preserved. No Shared runtime or consumer-pin change was required.

## Resource use and remaining work

Evidence occupies about **1.12 MiB**. All seven generated exports (**28,988 bytes**)
were individually contained and hash-checked before removal; empty directories
remain. Owned build/test/GUI jobs ended, and the named compiler server was shut down.
No WSL, backups, clones, corpus/payload copies or publication occurred.

Raw extraction takes time proportional to entries and copied bytes, with metadata
and path storage proportional to entry names and constant payload-copy buffers.
Zlib and filesystem costs remain external; staged disk use follows the current
output. Complete source-hashed callable reviews and repository-wide quality work
remain separate gates.

Next: WAD/HED retained companion inputs and bounded extraction through the existing
operation, then PAK/PAB. Loaded GUI cancellation/replacement and failed-retirement
races, full corpora, clean recursive restores/publishes, Linux/macOS, broader
rendering/media fidelity, documentation and licensing remain open.
