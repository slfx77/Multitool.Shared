# AWE visual review and portrait presets

The owner requested actual renders and application screenshots to make progress
reviewable, then clarified the Garry's Mod inspiration:

- Characters face right in a shallow three-quarter head-and-shoulders portrait.
  Eyes should face the viewer when the rig provides supported eye posing.
- Props use true isometric framing with their front pointing lower-left.

The [local visual review](awe-visual-review-20260930.html) references original
retained PNGs in place. The images stay in ignored `TestOutput`; no corpus or
binary payload was copied into documentation.

## Implementation

Canonical Shared `4e89a03e` adds explicit `PortraitFramingOrientation` presets.
The character camera uses 30-degree azimuth and 10-degree elevation as the first
visual comparison; the object camera uses opposite-side 45-degree azimuth and
35.264-degree elevation. Camera-relative crop measurement uses the same preset.
Neither preset mutates the actor, idle pose, equipment, authored gaze or source
geometry. Face anchoring, orthographic projection and full depth remain shared.
The common recipe identifier is included in AWE's loose and archive model cache
keys so existing thumbnails are regenerated without deleting the cache.

The existing AWE GUI payload also exposed a startup regression. Its Models pane
sets the shared gallery to List, but cleanup commit `afb7128b` removed the
`ListPanel` XAML resource still used by `ThumbnailGallery.ViewMode`. The native
crash dump retained the precise missing-resource exception. The original
virtualized `ItemsStackPanel` resource is restored with a code-reference comment.

For AWE, the six changed Shared files are backported unchanged as `e558ea72`
on top of its previous `a234b63c` pin. This keeps unrelated, still-unvalidated
Granny export work outside this focused adoption. Shared authoring remains in
the canonical repository; the consumer submodule only changes commits.

## Validation and remaining work

`PortraitPresetsCore02` compiles Core and Core.Tests with the maintained Full,
isolated build policy and passes all 76 portrait framing, region and anatomy
checks without skips. Assertions cover the actual projected image side with
Y-up and Z-up coordinates, optional anatomy, crop containment and depth.
`PortraitPresetsCore01` compiled Core but had a receipt-wrapper return-code bug;
it did not execute the tests and is not counted as test evidence.

`PortraitPresetsAweGui01` builds the Windows application with 755 warnings and
zero errors. Its five application source edits were committed unchanged as
`1bd232e` (camera/cache adoption) and `a5771b9` (the earlier WinUI export review).
The build receipt hashes those exact edited files separately from its base
`99fcaba`; this is source correspondence evidence, not a clean-checkout publish.

`PortraitPresetsAweCapture01` produces the new 512-square Reporter portrait with
the same verified idle. The second CLI case refuses the prop because the existing
`--portrait` command requires recognized character anatomy. That failure is kept
in the receipt; it is not presented as a successful prop CLI capability.

`PortraitPresetsAweGuiScreens01` records the actual rebuilt GUI: the character
thumbnail, selected paired idle at zero, native model viewer, animation controls,
and the OMT archive gallery. The prop image is a screenshot of the native gallery
tile for `records/00000006`, not a standalone CLI render. List/Thumbnail switching
works after restoration of `ListPanel`; the inspector can collapse. The source
replacement from the character folder to the OMT archive completes successfully.
The screen captures retain the derived-appearance warning. Eye posing is not
implemented by this change, and screen-reader announcements remain unverified.

The subsequent adapter check distinguishes face landmarks from gaze controls:
Granny 1 identifies eyelids, and Biologist's named controls identify eyebrows.
Reporter's weighted facial controls have not been verified as independently
poseable eyeballs or pupils. Its retained normalized model has no morph targets.
Shared capture reads the borrowed pose without mutating it. Viewer-directed
gaze therefore still needs verified eye geometry, pivots/axes and movement
limits, followed by a capture-owned pose override; rotating a landmark alone
would not establish correct eye motion. The checked BMT eye assembly/material
paths do not supply a reusable gaze solver.

Historical renders on the page establish only the listed checkpoint behavior;
they do not establish current Granny export fidelity, all actor bindings,
complete AWE migration or release readiness.
