# NMT loose DDX companion file-range reads — October 9, 2026

Runtime **42f688d13324943296c8801f7dca03fad28e6db3**; recorded/working Shared
**a99845df58ab584a684d77e8f060c25d82e81644** remains unchanged.
This is a scoped committed component with root-reviewed evidence.
The [machine receipt](nmt-ddx-loose-companion-20261009.json) preserves the three
claimed source hashes, seven guarded inputs, newline-normalized committed-blob
comparisons, four consumer payload hashes, commands and terminal evidence hashes.

The existing resolved companion path is reopened through
`DdxArchive.ReadAllEntries(path)`; its local handle closes before independently
owned arrays return. File-range reads remove the extra loose-source whole-container
copy. The eager raw texture dictionary and archive/thumbnail byte fallbacks remain.
This does not retain an original DDX input stream or make texture loading lazy.

| Selected gate | Actual result | Runner time |
| --- | --- | --- |
| [Full portable](../../../NeversoftMultitool/TestOutput/ddx-loose-companion-20261009/portable-1-result.json) | 931 warnings / 0 errors | 266.511 s |
| [Full Windows](../../../NeversoftMultitool/TestOutput/ddx-loose-companion-20261009/windows-1-result.json) | 344 warnings / 0 errors | 273.246 s |
| [Focused tests](../../../NeversoftMultitool/TestOutput/ddx-loose-companion-20261009/tests-1-result.json) | 20 passed / 0 failed / 0 skipped | 5.892 s |
| [Parser/CLI tests](../../../NeversoftMultitool/TestOutput/ddx-loose-companion-20261009/parser-1-result.json) | 4 passed / 0 failed / 0 skipped | 3.166 s |

**24 distinct passes include six new cases.** Both builds introduce no scoped
findings. Existing `Regex.Replace` warning S6444 moved from line 830 to 843;
[the diagnostic record](../../../NeversoftMultitool/TestOutput/ddx-loose-companion-20261009/portable-1-diagnostics.json)
retains the unchanged-expression evidence. The optional whole-level corpus run
was not executed; original-game and GUI acceptance remain open.

Root verified current hashes and decoded gzip roundtrips, then individually retired
all four plain logs: **996,508 bytes → 34,964 bytes** gzip. Current log pointers in
the machine receipt target gzip; original hashes and verdicts remain.
[Storage evidence](../../../NeversoftMultitool/TestOutput/ddx-loose-companion-20261009/storage-hygiene.json)
records **125,044 bytes** retained before storage metadata, all four commands
terminal, known owned compiler pipes absent, and zero new GUI runs, exports or
corpus/payload copies.

The raw dictionary still retains O(sum of raw texture payload bytes). These checks
do not establish global memory, performance or fidelity improvement. Validation
used the actual inherited dirty consumer checkout; clean recursive builds, wider
original-game/GUI coverage, release qualification and whole-program migration
remain open. No Shared runtime or R6 completion is claimed.
