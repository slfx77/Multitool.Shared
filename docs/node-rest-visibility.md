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
