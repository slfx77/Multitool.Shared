# Neversoft native DDM preview

October 8, 2026. NMT runtime `f95ec8f5b1c68551f055c1ad200676c438452cbd`
adopts exact Shared `099ffc2dc4f2214ce1af4eb8a9a271a2cd6240a7`.
This closes one component checkpoint, not application or release acceptance.

Supported loose static DDM models now feed Shared's native scene presenter directly.
The application retains parsing, companion resolution and format admission. Existing
normal smoothing is reused without changing source vertices or export behavior.
Archives, placed levels, animation and unsupported materials retain their existing
viewer routes. PNG preparation stays available without replacing the native view.

All **56 affected portable tests pass**, including a five-model real-corpus normal
comparison. NMT's first accepted Full Windows build passes **352 warnings/0 errors**;
no owned-source diagnostics remain, but existing analyzer debt remains. Actual GUI
checks cover Maps-first loading, textures, exact triangle picking, highlight,
wireframe, navigation, lazy PNG preparation/dialog cancellation, refresh and closure.

Those GUI checks found stale viewport dimensions after refreshing a wide view,
restoring its file list, and reloading. Shared now waits for current normal layout
before framing a revealed view. Its Full gallery build passes **921 warnings/0 errors**;
all **nine** native probe checks pass, including cancellation and resource release.
NMT's settled-pin incremental build passes **35 warnings/0 errors** (existing package
advisories). The preceding 998/0 adoption build overlapped completion of local pin
checkout and is retained as provisional evidence. The final actual consumer repeats
the previously failing sequence successfully and exits **0**.

## Actual application views

- [Native picking and highlight](../../TestOutput/nmt-native-ddm-20261008/native-inspection.png)
- [Native wireframe](../../TestOutput/nmt-native-ddm-20261008/native-wireframe.png)
- [Correct framing after refresh and panel restoration](../../TestOutput/nmt-native-ddm-20261008/native-reloaded.png)
- [Preserved placed-model compatibility route](../../TestOutput/nmt-native-ddm-20261008/placed-compatibility.png)
- [Source and payload hashes](../../TestOutput/nmt-native-ddm-20261008/candidate.json)

The original THPS2X controller has a real PSX placement and remains a Maps entry.
The native model check uses two temporary hardlinks to the unchanged DDM/DDX,
intentionally omitting that placement companion. This certifies standalone model
presentation, not placed-world fidelity. No corpus payload is copied or modified.
The bounded evidence folder retains fixture paths/hashes, logs and exit receipts.

## Open work

Source labels/navigation, native CLI camera reproduction, rendering-option parity,
other formats/archives/worlds and animation admission remain open. Failed native
cleanup stays retained but cannot yet be retried. In-flight replacement, wider
fidelity, platform/publish, quality and release acceptance remain outstanding.
The full six-milestone program and TB1-TB6 continue. AWE and Bethesda pins are unchanged.
