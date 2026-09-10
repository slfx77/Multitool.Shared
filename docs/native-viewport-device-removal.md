# Owned native device removal probe

The separate `--native-viewport-device-removal-probe <new-trace.jsonl>` gallery
mode exercises actual API-induced failure of the fixture's own D3D12 device.
The ordinary [two-host probe](native-viewport-probe.md) continues to require zero
failures. Shared NativeViewport, NativeViewportSession and application adapters
are unchanged by this fixture increment.

The command is admitted once, after both actual mounted hosts have presented at
least three frames. The pool queries its retained native object for Device5 and
records actual support and initial device health. An unavailable interface is an
explicit unexecuted gate, not a substitute success. On a supported healthy
device, the fixture calls the public `ID3D12Device5.RemoveDevice` method once.
The target is this process's owned COM device; no GPU-wide TDR, driver restart,
display reset or external process operation is performed.

[Microsoft documents RemoveDevice](https://learn.microsoft.com/en-us/windows/win32/api/d3d12/nf-d3d12-id3d12device5-removedevice)
as making the device unusable and signaling its fences to `UINT64_MAX`.
[GetDeviceRemovedReason](https://learn.microsoft.com/en-us/windows/win32/api/d3d12/nf-d3d12-id3d12device-getdeviceremovedreason)
and the actual fence value supply the evidence. The sentinel is never ordinary
successful fence completion. Since D3D12 devices are
[singletons per adapter within a process](https://learn.microsoft.com/en-us/windows/win32/api/d3d12/nf-d3d12-d3d12createdevice),
both hosts sharing this device are expected to fail; this case does not claim an
independent same-process replacement device or recovery.

The next actual composition callbacks pass through the unchanged shared host.
Its normal failure path stops rendering and releases surfaces. The fixture
records expected failures only from the exact left/right host and the actual
`render native frame` operation after an observed failing removed-reason HRESULT.
Wrong operations, foreign senders or unproven removal remain unexpected failures.
The shared cleanup receives `DeviceTerminal` only from actual native evidence;
the probe request flag alone never proves retirement. Backends and counted leases
remain owned until mounted `WindowLifetime` cleanup retires both, then their
common device. Failed cleanup retains the existing staged ownership.

The isolated normal build completed with zero errors and the same 17 upstream
SharpGLTF warnings; the new fixture files produced no warnings. Exact PDB/source
checks verified 31 gallery files plus 8 virtual generated documents and 60 Shared
WinUI files plus 19 virtual generated documents. On the same verified payload,
normal mode passed 11 native checks and the separate removal mode passed 7.
Both processes closed normally with exit code zero.

The actual removal run used an NVIDIA GeForce RTX 4080 on Windows build 26200 at
96 DPI. Device5 query succeeded with IID `8b4f173b-2fea-4b80-8f58-4307191ab95d`.
The one API call changed the native reason from S_OK to `0x887A0005`, and the
actual fence read `18446744073709551615`. Both native render callbacks encountered
that sentinel and reported one failure each. Both successful-Present counts
stayed at 173 after removal. Two surfaces were retired while mounted; both
renderers/leases and the one common device were then released in prerequisite
order. No ordinary `Drained` proof followed the removal, and no unexpected native
or trace failure occurred. Exact-HWND captures show live generated output before
removal and the still-responsive native window with both surfaces detached after
failure.

Evidence is preserved under `TestOutput/pending-native-viewport/` in
`device-removal-build-v1`, `device-removal-normal-native-v1` and
`device-removal-native-v1`. The reusable `test-device-removal-v1.ps1` accepts
`-Executable` and a fresh `-OutputDirectory`; its exact helper/source/capture
hashes are recorded in the acceptance manifest. This is one actual API-induced
failure case. Physical GPU faults, TDR timing, recovery/recreation, other-process
rendering, multiple adapters/DPI configurations and game fidelity remain outside
this result.

The combined Shared graph at `d3af9e3` passes a normal locked build with no
warnings or errors and seven actual removal checks. Its gallery PDB binds
31 physical plus 8 virtual generated documents; WinUI binds 61 plus 19. All
538 captured tracked inputs remain unchanged through execution. The exact
owned device again reports `0x887A0005` and the terminal fence sentinel, both
hosts report their real render failures, and mounted cleanup closes normally.

The first combined helper attempt stopped before API admission because the probe
did not own the foreground window, then closed normally. Commands in this test
use exact-process UI Automation `InvokePattern`, and captures use the owned HWND;
no keyboard or mouse input is sent. The independently reviewed v2 helper removes
that unrelated foreground prerequisite while preserving HWND/process, enabled
control, stable bounds, real pixels, frame progression and native cleanup checks.
Its show/position calls use nonactivating flags; the application may still request
activation during launch. The original attempt is preserved separately.

`TestOutput/pending-native-viewport/merged-device-removal-v1/acceptance.json`
binds the actual combined run. `test-device-removal-v2.ps1` is the reusable
UIA-only helper. This result does not claim physical input, arbitrary device
failure timing, recovery, or additional DPI coverage.
