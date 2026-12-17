# Prepared-input retirement: consumer qualification R2

The affected AWE and NMT builds now pass at their committed application sources
and exact Shared pins. Interactive lifecycle and release acceptance remain open.

| Component | Actual source | Result |
| --- | --- | --- |
| Shared Core | Runtime `a4f4a914`; guarded metadata successor `a3eff0bb` | Reused the original 144/144 cases and three PE/PDB pairs. No Core rebuild or test repeat. |
| AWE | `3fa18acc12a90e83691e6a74f4cb0ff2e047f3d2`, Shared `3f35ea72f41c3da85a5e177b79feee786f32e930` | Test-project build 22 warnings / 0 errors in 1m04s; 52/52 cases, zero failures/skips; Windows build 256 / 0 in 2m58s. |
| AWE source correspondence | Same committed source and actually executed test payload | Seven PE/PDB pairs, 17 distinct source documents and 39 occurrences match across producer and deployed assemblies. |
| NMT | `dfbf76283de8f76f2081507ce34a3f22c957470c`, Shared `0a2093e6128c780b231929c943c49313ffd60e4c` | Windows build 293 warnings / 0 errors in 3m55s. The actual `LevelsTab.xaml.cs` document matches its Windows assembly/PDB pair. No NMT portable/test repeat. |

R2 seal `1848d0b777075f8bd1ed9374ee5959f1c785c13e4a63548b374026fe03b090f2`
retained the original source, index, lock, README, pin and receipt guards.
The 22 protected Core/AWE payload hashes remained unchanged. Only AWE's test
project rebuilt its portable output, with project-reference builds disabled.
Both Windows builds used Full analyzers, Release, isolated compilation, one node,
locked/no-restore inputs and normal memory admission. Warning totals describe
these actual builds; they do not clear existing diagnostic debt.

The original R1 AWE 51/52 result remains preserved. Its new storage-order test
passed its behavior assertions but failed during final deletion after ordered
cleanup had removed the parent directory. `3fa18acc` added only the teardown
existence guard and its callable review; assertions, runtime and pin stayed
unchanged. R2's owned test process 32212 exited normally with code zero, was
confirmed absent, and released its lease without a timeout.

The first R2 binding launch failed before comparison: dot-sourcing the immutable
parent script inherited the wrapper's validated `Phase` variable, colliding with
the parent's case-insensitive `foreach ($phase ...)`. The failure is retained in
`attempt-r2/awe/binding-launch-failure.json`. A separate adapter executes the same
hash-checked parent binding source in an isolated child scope. Both binding
phases then passed without changing a sealed input, parent helper or payload.

The borrowed build window was returned immediately after the final binding.
No GUI, native capture, decoder, conversion, platform publish or release ran.
AWE replacement/cancellation and failed-cleanup interaction, NMT map tile/source
retirement, and scoped CA2215/CA1068 and other actionable findings remain open.
The independent DevTools operator-call candidate was outside every guarded
input and remains unbuilt/unexecuted.

[Machine-readable receipt](validation/prepared-input-retirement-r2-20261019.json)
records exact commits, process outcome and hashes of actual evidence. The original
[R1 record](prepared-input-retirement-qualification-20261019.md) remains historical.
