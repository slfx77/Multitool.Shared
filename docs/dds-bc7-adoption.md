# BC7 DDS decoding and AWE adoption

Shared uses BCnEncoder.Net 2.2.0, already used by Bethesda, for typed DXGI 98
(BC7_UNORM) and 99 (BC7_UNORM_SRGB). It calls the block decoder into reused caller
storage. No codec implementation is copied. The wrapper remains 0BSD; upstream
MIT notices and exact versions are distributed with Media.

`DdsImageDecoder` preserves source sRGB and alpha declarations. Decoded bytes are
not linearized or premultiplied. Reserved no-mode blocks follow Direct3D's
zero output, explicitly bypassing the codec's diagnostic magenta substitute. Typeless BC7 (97), BC6 HDR (95/96), arrays, cubes,
volumes and unsupported alpha meanings remain explicit exclusions. Header-only
inspection does not imply a valid payload. Top-only stream decoding validates its
own extent and ignores incomplete lower data; selected mip decoding validates the
authored chain. Both share the existing 16 KiB encoded / 64 KiB decoded tile path,
restore the borrowed source position and leave it open. The full returned image
has a separate caller-supplied byte budget. The codec has bounded per-block scratch
allocations; decoding is not allocation-free.

AWE's actual DDS adapter delegates only these new compressed layouts to Shared.
Its existing packed-mask floor scaling, missing-channel values, output metadata
and stream advancement remain. Archive, loose-file and thumbnail metadata probes
include the DX10 extension; PNG export uses the same decoded pixels. Original file
exports are unchanged. Valid top previews survive missing lower mips and expose
the existing chain diagnostic. No GUI control or independent decoder is added.

Native GLB texture admission is separate; this increment does not claim a new GPU
texture path. Private BC7 game-corpus and actual GUI interaction evidence remain
open. Focused synthetic cases use independently authored blocks and explicit
pixel expectations, not encoder/decoder round trips. Shared source `7a236d0` passes a locked Release build and **162/162** focused
DDS cases, no skips. `Bc7SharedRestore01`, `Bc7GalleryRestore01`,
`Bc7SharedBuild01` and `Bc7SharedTests01` are recorded under
`TestOutput/archive-waveform-20260914/`. Seven dependency locks changed only for
BCnEncoder.Net 2.2.0 and CommunityToolkit.HighPerformance 8.4.0. The build reports
104 existing warnings with none in changed source. Both upstream licenses and
the BC7 notice are present in the built Media consumer's output. AWE `db8983c` pins that exact source; its locked portable Release and **114/114**
selected consumer cases pass, no skips, with 36 existing warnings and none in
changed files. AWE's output also contains the upstream licenses and notice.
Receipts: `Bc7AweRestore01`, `Bc7AweBuild01`, `Bc7AweTests01` in the same location.

No GUI retry was attempted while the earlier Windows output was locked by
running AWE PID 40592. The owner subsequently authorized normal closure; the
[September 28 GUI follow-up](awt-image-native-gui-20260928.md) records the current
Windows build/startup and actual BC7 mip selection. Private BC7 corpus and
Linux/macOS evidence remain open. Current callable review hashes need refresh;
no broad quality or release completion is claimed.
