# Authored node visibility

`SceneNode.Visible` retains node-local authored rest visibility and defaults to
`true`. The pose bank resets to that value for rest, seeking and clip replacement;
normal animation mixing supplies its missing weight from the same rest value.
Presentation inherits hiding through ancestors. Hidden nodes retain transforms,
skin joints, geometry, animation targets and exact document identities.

Composition and GLB coordinate, layer, affine and reflected-face lowering preserve
the declaration. GLB writes hidden rest as `KHR_node_visibility.visible=false`;
adding a visibility animation no longer overwrites that rest. The extension is
declared used, and fidelity reports explain that unsupported viewers display the
hidden subtree. Existing visible-default exports retain their schema behavior.

Blender packages with hidden rest use revision 9 and the existing evaluation layout
2, 3 or 4. Earlier packages retain their existing revisions. The optional node
`visible` field defaults to true; revision 9 prevents an older importer from silently
ignoring false. Native drivers propagate local visibility to geometry while
transform controllers continue evaluating. Static packages use the same drivers;
clip switching restores authored rest. Revision 9 also retains reflection and
palette-native metadata behavior. Shared thumbnail revision 5 invalidates prior
cached artwork that ignored source rest visibility.

Focused tests cover inherited static hiding, independent composition, weighted
animation/seek/rest, real GLB export and hidden pointer rest, Blender package
revision admission and importer driver/rest wiring. The existing real Blender
property-animation fixture now includes hidden parent rest. Test execution and
consumer acceptance are recorded separately in the active work record.

## GLB animation import

The shared importer now reads the material-color, alpha, emission, specular-color,
per-map UV-transform and node-visibility pointer channels emitted by the shared
writer. It preserves STEP, LINEAR and cubic values/derivatives, original material
and node indices, separate texture-role occurrences and property channels beside
native matrix/basis tracks. Hidden rest is retained on imported nodes.

Unsupported properties remain explicit failures. Independent RGB-component
pointers are not yet composed into RGB tracks. Animated UV layers combined with
transmission remain unsupported because the source-layer contract lacks a
transmission role; ordinary transmission import is unchanged.

Shared Media `7849e65` passes 130 focused C# cases and 74 Python importer
checks. Final Core `2efa1a6` passes nine hidden-rest/property cases; Native passes
116 cases, Blender passes 42 cases, and actual Blender 5.1 readback passes its
explicit integration case. Core's first executed run exposed a real hidden-rest
fallback error when no property bank existed; the pose workspace now reads the
node's authored visibility. Earlier fixture errors and memory-admission timeouts
remain in their original receipts.

AWE `1f1cdaf`, exact Shared pin `2efa1a6`, passes 62 focused consumer cases and
locked Windows Release with zero warnings or errors. Actual AWE shows red at
rest, orange with shifted checker coordinates at one second, hidden geometry at
two seconds and green at three seconds. Rest pose restores the authored red
checker. These are screenshot/UI Automation observations, not numeric GPU pixel
parity or game-engine acceptance. Initial capture/layout recovered after maximizing;
no underlying cause was established. Normal closure leaves zero graphics leases
and no window-owner failures; PID 54592 is gone.

Receipts: `TestOutput/archive-waveform-20260914/PropertyImport*`, including the
GUI payload hashes, fixture identity, interaction observations and shutdown trace
in `PropertyImportAweGui01`. All scoped checks are terminal. Wider AWE migration,
private-game coverage, quality and release acceptance remain open.
