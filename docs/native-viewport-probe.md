# Actual native viewport gallery probe

Launch the development gallery with `--native-viewport-probe <new-trace.jsonl>`
to open two real `NativeViewport` controls. This opt-in window uses a minimal
gallery-only D3D12 provider and generated colors with moving rectangles. There
is no game renderer, mesh import, browser, or software fallback in the probe.

Each panel owns an actual composition swap chain, two back buffers and render
target descriptors. Both leases refer to one hardware device, direct command
queue and fence. Rendering submits clear commands and reports presentation only
after the native `Present` call succeeds. The shared host supplies the current
surface generation; trace fields include real native device/surface identities,
frame numbers, pixel dimensions, adapter name and thread identity.

The commands remove and restore the exact left control, finally dispose it,
read both current sessions, and request coordinated window closure. Removing
the left control should retire only its surface; its renderer and counted lease
remain. Remount creates a new surface for the same retained owner. Final disposal
of the left host should leave the right host presenting on the original device.
`WindowLifetime` attempts both host retirements while their XAML roots remain
mounted, then retires the shared pool. Panel detach failures retain buffers and
native chains; child cleanup failures retain device prerequisites for retry.

GPU retirement requires an actual completed fence or an observed device removal.
A bounded, non-pumping Win32 wait returns an explicit failure if completion is
uncertain. The probe does not reinterpret released COM wrappers as terminal
device proof. Trace writing failures are counted separately and cannot interrupt
an ownership transfer that has already completed.

The native gate verifies visible output from both exact host bounds,
actual right-hand frame progress during left removal and final disposal, new
surface identity after remount with unchanged device/lease identity, resize,
and normal close with zero owners and no trace/native failures. Merely compiling
the probe, seeing nonzero frame counters, or exercising mock interfaces does not
establish this native result. Source/PDB, hardware, DPI, trace and pixel evidence
must be recorded for the tested payload. The successful isolated normal build passed
with zero warnings and errors. Exact assembly/PDB checks verified 31 gallery files
plus 8 virtual generated documents and 60 Shared WinUI files plus 19 virtual
generated documents. The actual two-host run passed 11 checks and closed normally
with exit code zero on an NVIDIA GeForce RTX 4080. Five exact-HWND capture
sequences showed the rendered yellow marker moving 54 physical pixels in every
admitted host, with stable marker size. The left host stopped rendering while
removed, remounted in a new surface generation, and finally retired while the
right host continued on the original device. Final actual fence target and
completion were both 896; both leases and the device were released with no native
or trace failures. These are isolated fixture results, before any combined-main
gallery build.

The actual pixel-to-UIA host scale was 1.0 in both axes. Multiple-DPI monitors,
device removal and uncertain-fence failure injection were not exercised by this
normal hardware run. No game animation, camera, picking, material or neutral-scene fidelity is
claimed by these generated-color frames.

A separate [owned-device removal probe](native-viewport-device-removal.md)
exercises the explicit Device5 failure API. Its expected-failure contract and
evidence are separate from this normal two-host result.

The package references are confined to the gallery project. See its
[MIT notices](../tools/Slfx77.Multitool.ControlGallery/Rendering/NOTICE.md) for the
donor patterns and exact dependency provenance.

The source/build receipt is `TestOutput/pending-native-viewport/gallery-v2`, and
the preserved native run is `gallery-native-v1` under the same output root.
`gallery-v2/marker-refinement.json` binds every original capture and metadata
file and rechecks actual marker movement, without claiming a second native run.
The reusable `test-gallery-native-v2.ps1` accepts `-Executable` and
`-OutputDirectory`; it uses the adjacent pixel checker and the maintained local
exact-HWND capture helper recorded in the acceptance manifest. The original
v1 harness/run remain unchanged historical evidence.

The combined Shared graph at `e9c8f38` also passes the normal locked build and all
11 native checks. Its gallery PDB binds 31 physical and 8 virtual generated
documents; the combined WinUI PDB binds 61 and 19 respectively, including the
accepted checkbox display bridge. All 535 captured tracked inputs remain unchanged
through that run. Final actual fence target/completion are both 897; normal exit
and zero owners are verified. The receipt is
`TestOutput/pending-native-viewport/merged-gallery-v1/acceptance.json`. A subsequent
15-callable Core quality merge changes only XML and review files;
`quality-merge-equivalence.json` records that distinction without relabeling this
native execution.
