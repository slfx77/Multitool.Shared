# Neversoft shared 2D maps — October 9, 2026

Runtime `74cb7dd194297863d41619f9cead91858b27ca8a`; unchanged Shared `56ebdd274187933712b13ca517c7c60cf22cd96c`.

**Current NMT 2D map checkpoint (October 9):** Runtime **74cb7dd1**
adopts existing Shared MapPreviewControl for GBA/GBC Levels; exact recorded/working
Shared **56ebdd27** is unchanged. The independent image preview and layer dropdown
are removed. NMT retains decoding, defaults, source ownership and PNG policies;
Shared provides native layer choices, navigation, filtering and presentation.
One lazy layer is prepared off-thread with stale-result rejection and drained
source leases. Separate layer views are retained without assuming art/collision
alignment or world coordinates. A classified unnamed-row routing repair preserves
the original GBC test and all named-row behavior.
Full portable **931/0**, Windows **338/0**;
**31 focused passes, 0 failures**, 3 explicit GBA corpus cases not run.
Each build's frozen inputs stayed fixed; deployed Shared WinUI matches the child output.
The initial 19-pass/1-failure run remains recorded. There are no scoped diagnostics;
inherited debt remains. GUI layer/source/nav/cleanup checks, full localization,
2D↔3D mapping, inspection and release acceptance remain open. Shared's nearest
filtering default is a deliberate visible change from the old enabled filtering.
Next: shared search for NMT's file/node script tables with retained hidden focus.
Full M1-M6/TB1-TB6 remains active.


| Area | Implementation | Consumer integration | Acceptance |
| --- | --- | --- | --- |
| Map controls | Existing Shared native map control | Actual Levels XAML instantiates it; independent image/layer controls removed | Windows compilation passes; interactive checks open |
| Pixels and exports | Existing GBA/GBC producers and PNG operations retained | Borrowed original raster, serialized render/export access, source leases | Adapter ownership/bounds checks and existing GBC golden pixels/protected PNG checks pass |
| Lifecycle and view | Latest-only preparation, source/request authority, drain before retirement; separate layer poses | Existing window snapshot and exact entry lifetime, no parallel source owner | Source switching, rapid layer changes, collapse/navigation and disposal interaction open |
| Coordinates and inspection | Explicit pixel units and distinct layer frames | No inferred art/collision registration, no new pick provider | World mapping, 2D↔3D focus and picking are not qualified |

The first focused run passed 19 cases and failed after the GBC pixel assertions:
the existing default-initialized facts had no filename and the DDM Models check
dereferenced it. The narrow null-safe suffix check preserves named-row behavior,
lets explicit cartridge-level flags reach their existing rule, and keeps every
original corpus assertion. Two additional unnamed GBC/NDS cases pass; nine new
adapter cases verify borrowed RGBA, alternatives, identity and malformed input.

Both Full builds use the maintained coordinator, normal admission, MaxNodes=1,
ShutdownAfter and --no-restore. Recorded source, locks, Git blobs, application,
Core and actual Shared WinUI payload hashes are in the machine receipt. The
first Windows run found 19 authored warnings. App-only analyzer corrections
were verified by the final Windows build; the four portable-compiled Core/test
sources and 29 locks did not change, so its build and tests remain applicable.
four inherited staged deletions and unrelated dirty source remain preserved;
these are scoped gates, not clean recursive builds or platform release checks.
Owned completed logs were compressed and byte-verified, then originals and two
published claim drafts were hash-verified and retired, freeing
3,530,923 bytes. No new GUI, WSL, backups, payload copies,
peer source/pin changes or publication.

[Machine receipt](nmt-level-map-20261009.json).
