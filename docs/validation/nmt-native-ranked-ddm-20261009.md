# Neversoft native ranked DDM — October 9, 2026

NMT implementation **0a81e6d7b807836ed2333406ac1bfed4810e8848** adopts exact Shared
**09f6610ca10afb936c926e3ad578a0fbe92de201**. The recorded and working pins match.
The [machine receipt](nmt-native-ranked-ddm-20261009.json) records four source,
three Windows payload and six original DDM/PSX/DDX fixture hashes.

Placed opaque DDM rank groups now use Shared's native world presenter. The adapter
retains the compatibility viewer's first mesh ordering declaration, independently
selects its first nonzero local normal offset, and attaches typed ordering and
view-depth rules. Raw material priorities remain intact. Material variants are
reused within each mesh group. Offsets affect isolated mesh content roots once;
authored placement transforms and descendants are unchanged. Presented bounds
and original source identities follow that same composition.

The existing compatibility policy is retained: rank bias is capped at eight;
perspective distance becomes `(1-b)*distance-b`, and orthographic depth adds
`-0.05*b`. Native forward D32 and browser logarithmic depth have different
quantization. This is compatibility-viewer preservation, not proof of the Xbox
engine's rendering rules. Active blending, sky, deformation, unsupported textures
and unknown native extensions retain the compatibility path. Ordinary preview
and export admission, commands, options and output conventions are unchanged.

Validation:

- Full initial portable build **1366 warnings / 0 errors**; final affected build
  **314 / 0** after repairing two introduced helper performance findings.
- Full x64 Windows build **988 / 0**. No final diagnostics in the four changed
  component files; repository warning debt remains.
- **74 focused tests pass**, including 15 ranked cases, source ownership,
  hierarchy, malformed declarations and unchanged ordinary/export admission.
  One existing explicit corpus-normal test was not run.
- **Six actual NMT GUI checks pass:** original ranked controller selection in
  Levels, native perspective and orthographic previews, Settings round trip,
  retained collapsed panel/search/export check, and replacement with original
  ordinary Earth. Front, Right and Back named-view commands also succeed.
- Actual captures were visually reviewed. The application accepts normal close,
  finishes shutdown and writes no stderr. Its exit code could not be recovered
  from the subsequently acquired process handle; no exit-zero claim is made.

![Original Xbox controller button face in NMT's native viewport](../../../NeversoftMultitool/TestOutput/ranked-native-world-20261009/nmt-controller-buttons.png)

[Perspective](../../../NeversoftMultitool/TestOutput/ranked-native-world-20261009/nmt-controller-perspective.png),
[orthographic](../../../NeversoftMultitool/TestOutput/ranked-native-world-20261009/nmt-controller-orthographic.png),
[back](../../../NeversoftMultitool/TestOutput/ranked-native-world-20261009/nmt-controller-front.png)
and [Earth replacement](../../../NeversoftMultitool/TestOutput/ranked-native-world-20261009/nmt-earth-replacement.png)
are genuine application captures. The controller's physical button face is the
source-coordinate Back named view. The earlier compatibility image remains
separate historical evidence; these differently framed captures are not a
pixel-identical comparison.

Windows refused actual pointer input with `foreground_not_target`, including
after the documented focused-capture command. Pointer inspection, source reveal,
cycling and drag suppression remain open. Shared's separate synthetic GPU depth
and original-coordinate picking qualification is recorded in the
[mechanism receipt](native-view-depth-offset-20261009.md).

The existing Visibility section still says to select a level despite the selected
DDM and has no applicable groups; that guidance remains a presentation gap.
Broader variants, animated/material fidelity, renderer merge, quality, licensing,
platform publishes and release readiness remain unfinished. The original four
staged deletions, unrelated source changes and peer pins are preserved. No corpus,
executable copy, backup, WSL startup or publication occurred. All six milestones
and TB1–TB6 remain active.
