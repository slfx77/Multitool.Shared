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

## Source navigation follow-up

NMT `5dd6a4a7` retains the original source path as display metadata and routes
Shared's Open source command to the exact retained model row. Request, source
generation, document and selected target are checked before navigation and again
before deferred focus. Revealing a collapsed file list retains the camera,
highlight and export checks; refresh invalidates the old action.

All **41 affected tests pass**, including real-corpus normal comparison. Full
portable and Windows builds pass **933/0** and **352/0**, respectively, without
owned-file diagnostics. Actual NMT picking, source navigation, row keyboard focus,
refresh and normal exit pass. UI Automation's reported focus stayed stale; the
visible Tab transition to the row's checkbox supplied the keyboard evidence.
[Source/payload receipt](../../TestOutput/nmt-native-ddm-20261008/inspection-candidate.json)
and [revealed source row](../../TestOutput/nmt-native-ddm-20261008/source-row-keyboard.png).

The narrow viewport exposed hidden inspection text. Shared `e79116d6` separates
scrollable details from the command row at the existing fixed card height. Its
Full Direct3D12 build passes **646/0**; unchanged diagnostics remain in the file.
The settled-pin NMT Full Windows build passes **998/0**, retaining existing debt.
Actual narrow/wide details, pseudo-localization and Open source pass. The original
System default language is restored and the application exits **0**.
[Narrow details](../../TestOutput/nmt-native-ddm-20261008/inspection-narrow-fixed.png),
[expanded captions](../../TestOutput/nmt-native-ddm-20261008/inspection-pseudo-fixed.png)
and [exact payload receipt](../../TestOutput/nmt-native-ddm-20261008/inspection-layout-candidate.json).

## Decoded media return and replay

An independent VID1 check found a return/replay failure after Settings navigation.
Initial playback, backward seek and explicit resume passed, but Play after returning
stayed at zero. Shared `72292476` registers departure resets through the existing
decoded seek coordinator. Previous intent is canceled first; retired, still-attached
players cannot call a disposed coordinator or reset a draining decoder.

All **16 native probe checks pass**, including ordinary and pending-seek departure,
hidden-play rejection, retained-source replay, replacement and resource release.
Full gallery and NMT builds pass **921/0** and **998/0**; existing debt remains and
no introduced diagnostic appears on the changed lines. Actual `atvi.vid` returns
stopped at zero and stock Play resumes decoded frames and time. The native trace
shows a received Play at zero followed by Playing; the reviewed screenshot shows
the later frame at seven seconds. The clip had reached its end before the final
navigation reset, so the real-file run does not establish mid-clip departure timing;
the synthetic native probe covers that case. All owned windows exit **0**.

[Actual replay](../../TestOutput/nmt-native-ddm-20261008/vid1-replay-fixed.png),
[native probe](../../TestOutput/nmt-native-ddm-20261008/decoded-return-probe.json),
and [source/payload receipt](../../TestOutput/nmt-native-ddm-20261008/decoded-return-candidate.json).
The original failed screenshot/exit and probe traces remain beside these files.
Precise first-frame cadence, A/V synchronization, other tracks and broader media
acceptance remain open. Both temporary model hardlinks are removed; original
source hashes are unchanged (`fixture-cleanup.json`). No corpus payload was copied.

The peer-reported stale Blender layer test is repaired by `c3e794fe`: explicit
expectations now cover all 18 texture roles, including the three clearcoat roles.
All **18 cases pass**; Full test build **407/0** retains existing warnings. The
initial unsupported runner option and corrected invocation remain in the logs.

## Open work

Native CLI camera reproduction, rendering-option parity,
other formats/archives/worlds and animation admission remain open. Failed native
cleanup stays retained but cannot yet be retried. In-flight replacement, wider
fidelity, platform/publish, quality and release acceptance remain outstanding.
The full six-milestone program and TB1-TB6 continue. AWE and Bethesda pins are unchanged.
