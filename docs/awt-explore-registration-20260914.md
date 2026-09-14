**AWE's Shared Explore routing adoption passes scoped native integration and normal shutdown at `2a6e81e3894457350ed16ce4bd41595fdeb05c06`, pinned to Shared `4a50477cf84aa1ea19525591adcfec8f1bccbb10`.** The actual folder-routing, native audio replay and Archive roundtrip segments all complete. This closes the recorded route-adoption gate; workflow status ownership and broader migration remain open.

MainWindow now composes its seven folder routes and persistent Archive pane through Shared registration, retaining existing source, preview and window owners. The source, exact submodule pin and focused 21-span callable review are committed. A follow-up reuses the fixed Archive policy array to resolve the one new CA1861 warning.

| Build | Source | Emitted warnings | Errors | SDK / wall time |
|---|---|---:|---:|---:|
| ExploreRegistrationAwtGuiBuild1 | `244a6cb` | 49: 24 application, 25 dependencies | 0 | 92.25 / 96.105 s |
| ExploreRegistrationAwtGuiBuild2 | `2a6e81e` | 23 application | 0 | 50.02 / 52.397 s |

Build 2 does not recompile unchanged dependency projects, so their 25 prior warnings are not emitted again. **Only the new CA1861 is repaired; the 49-to-23 log difference is not a 26-diagnostic cleanup.** The exact 17 upstream SharpGLTF warnings retain their documented exception; other authored-code findings remain actionable. The final Windows 26100 payload has six matching assembly/PDB pairs and 641 runtime files totaling 249,011,631 bytes. Mutable WebView data remains excluded from the runtime inventory.

`ExploreRegistrationAwtGui1` records 702 observations and eight captures. All seven folder destinations retain their recorded native pane/navigation identities through parent navigation, Settings and English/pseudo language changes. The initial ASE is adopted once, and the remembered Models route restores the same selected model and native viewport. Empty catalogs in six initial destinations do not establish their game-format parity.

The 60-second silent PCM fixture exercises the native clock. Selecting the active Audio parent or child keeps playback advancing. Leaving for another workflow or Settings stops and resets playback; returning retains source, search and selection without restarting. Explicit replay advances again. Language changes here occur through Settings after deactivation; this is not an in-place language change during uninterrupted audio, audible-content validation or custom-codec coverage.

The retained Archive browser preserves all seven records, the checked duplicate occurrence `records/00000001`, and its original green 48-by-32 image through Data/Assets and Settings roundtrips. Returning to the folder establishes a new source generation: Models returns with its catalog and no selected preview. That expected source replacement is distinct from navigation retention. No export is written in this check.

Root separately reviewed all eight captured images. Startup and folder-routing-restored show both peach ASE triangles; the two audio captures show the selected PCM, native controls, silent waveform and 1:00 total. Both Archive captures show the same checked occurrence and green image. Pseudo presentation labels are visible and fit; complete metadata localization is not claimed. The launcher's original `visualReview.completed: false` remains untouched. The separately hashed `visual-review.json` records root's completed image review and matches all eight original capture hashes.

The owned application (PID 56292, HWND 1512486) closes normally with exit 0 and the HWND disappears. Failure is null, cleanup failures are empty, stderr is empty, preferences are restored, and source/payload/fixture hashes remain unchanged. The [evidence JSON](validation/awt-explore-registration-20260914.json) binds these receipts, helpers, five fixtures, source review, six PDB checks and eight images without copying their payloads.

A visible gap remains: the global status can show messages from inactive panes, such as `Found 0 images` while Audio or Archive is active. Active-workflow status ownership is the next context task and is not accepted as complete. Physical keyboard/splitter input, DPI/themes, active-scan shutdown races, rich renderer fidelity, custom codecs, exports and release readiness remain outside this run.

The [Shared routing](explore-registration-native-20260914.md), [splitter lifecycle](splitter-lifecycle-native-20260914.md) and earlier [Models/shutdown](awt-direct-model-catalog-race-20260914.md) evidence keep their original sources and failures. Portable 615 passes / 191 explicit skips remain at `1eccd0a` / `bc7a71e`; this Windows-only adoption does not relabel that suite or complete a milestone, original requirement or TB item.
