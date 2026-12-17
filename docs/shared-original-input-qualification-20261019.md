Canonical Shared Original export input retirement (`0ff29a91`) and named media-input staging (`7882515f`) are source-reviewed and pass focused qualification at `0d0d0b53`. Consumer integration remains pending.

| Evidence | Actual result |
|---|---|
| Core Full Release build | 769 warnings / 0 errors; 1m47.85s |
| Media Full Release build | 291 warnings / 0 errors; 35.40s |
| Original export tests | 26 methods / 33 cases pass |
| Media input tests | 23 methods / 81 cases pass |
| Passive correspondence | 11 PE/PDB pairs; 7 source documents / 15 occurrences |

All 114 cases pass with zero failures or skips. Owned test processes 71176 and 71688 exit normally with code 0, are absent, release their leases and do not time out. Each suite protects eight executed DLL/PDB files, including Processing; producer and test deployments match the bound source. This is Windows-hosted `net10.0` component evidence.

The Core build actually ran under parent freeze `38842170bb30b25528dc4adb10570179e47ba7e0db7fe325f553cb00dcbfc9a2`. Its first test child, 67316, exited 5 before executing tests because xUnit 3.2.2 rejected the older CTRF option names; its log and terminal receipt remain preserved. R2 uses the supported report flags and includes Processing in the payload guards. All 29 compiler/config inputs, five locks, HEAD and index remain equivalent. The explicit carry-forward receipt reuses the successful Core build; it does not claim a second build. Media compilation and both passing test runs use R2 freeze `5ca6da7ed81f16a646b25d9c54737501aebf67508a10acaec3332a03d7c2f449`.

The actual logs contain zero findings for the four bound runtime component files and `MediaProcessInputFileTests`. `OriginalAssetExportOperationTests` retains **13 actionable findings: 11 S6966 and 2 xUnit1030**. These remain open, including findings in new cases; this record neither waives them nor clears repository-wide diagnostic debt.

AWE/NMT adoption and source-last consumer integration remain open. This qualification does not establish GUI/native, decoder/playback, real-codec fidelity, rendering, performance, platform publish or release acceptance. See the [source hashes and receipt manifest](validation/shared-original-input-qualification-20261019.json); original evidence remains under `TestOutput/shared-original-input-qualification-20261019`, with passing successor receipts in `attempt-r2`.

## Later diagnostic-only successor

At `0cafc751`, all 13 findings in `OriginalAssetExportOperationTests` are cleared. The Full Release Core test-project build passes with 756 warnings / 0 errors (2m09.32s), and the unchanged 26 methods / 33 cases pass with zero failures or skips. PID 75072 exits normally, is absent and releases its lease. Three PE/PDB pairs bind four documents / six occurrences and all eight executed payload files match. Runtime is unchanged and Media81 was not repeated. The first passive binder path error and its separate metadata-only correction are retained; compilation and tests were not repeated for it. See the [current diagnostic qualification](validation/original-export-test-diagnostic-fixes-20261019.json). Repository-wide findings and AWE source-last export adoption remain open.
