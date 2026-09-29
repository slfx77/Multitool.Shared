# Animated transmission materials

Shared runtime `7c30743` removes the GLB importer refusal for materials combining
static transmission with animated texture transforms. The current verified code
is `31605bc`; subsequent commits in that range add or correct checks without
changing the runtime implementation.

`SceneMaterialSource.TransmissionFactor` retains an optional exact factor and
`SceneTextureLayerRole.Transmission` retains its original texture occurrence.
Summary projection consumes red; composition preserves the source factor and
remaps bindings without merging equal base/transmission occurrences. Absence stays
distinct from explicit zero. A zero-factor map still retains its animation.

GLB import/export supports offset, scale and rotation curves through the existing
`KHR_animation_pointer` path. Animated transmission-factor pointers remain
explicitly unsupported. Native rendering samples the retained occurrence through
the existing coherent pose and UV upload path. Optical shaders, alpha coverage,
frame ownership and the [thin-surface limits](native-surface-transmission.md) are
unchanged.

Blender source-transmission packages use **package version 11**, retaining the
existing evaluation version. Older documents retain their established package
versions. The importer preserves camera, visibility, palette, reflection and
billboard declarations under the new version; typed billboard dispatch also now
includes versions 9 and 10. Exact source-layer identity drives Mapping actions,
and the linear red result feeds Principled Transmission Weight. Unsupported
equations, factors/ranges, lighting and combined blend closures refuse explicitly.
GLB and Blender continue to make independent output decisions.

## Focused evidence

Receipts are under `TestOutput/archive-waveform-20260914/AnimatedTransmission*`.
They identify actual commits, locked Release builds and the unchanged four-GiB
admission gate. No private corpus or platform publication is implied.

| Boundary | Evidence |
| --- | --- |
| Core source/summary/composition | 22 cases pass at `7c30743` |
| GLB reader/writer | 74 affected cases covered; 72 initially pass, then all 47 reader cases pass after correcting two new fixture expectations |
| Native occurrence/UV sampling | 28 cases pass at `c39dbcb` |
| Blender admission/package | 66 cases pass at `d6055d6` |
| Blender importer helpers | 96 distinct cases covered; one existing palette-position assertion corrected, all four affected cases then pass |
| Actual Blender 5.1 saved-file readback | Pass at `31605bc`: graph connections, data/color interpretation, three clips, backward seeks and restored UVs; maximum error zero over 24 occurrence samples |
| Actual native GPU output | `d6055d6`: 166 checks, 34 captures, 27 presented frames; independent animated/static controls and seek/rest comparisons have zero pixel differences; shutdown releases all owners |
| AWE integration | Runtime `3de7d42`, tested `da60d70`, records `73a8445`, exact Shared pin `31605bc`; all 53 affected cases covered, including native preview/thumbnail admission and retained original export bytes |
| AWE native output | Five offscreen CLI captures/seven checks pass with literal white/black/cyan patches and exact rest/repeat equality; source and payload hashes remain unchanged |

AWE's final locked portable Release has 14 existing warnings; Windows Release
has zero warnings/errors. No changed-file diagnostics. The initial consumer test
failure expected one material instead of selecting the authored material referenced
by geometry; the importer also supplies its established default material. The
five corrected cases pass without a runtime change. CLI captures use separate
sessions and do not replace in-session seeking or full interactive acceptance.

Earlier failing receipts are retained. The test corrections distinguish an absent
map transform from explicit identity, Palette's stable index from the last enum
entry, and transmission data correction from the legitimate display-space
vertex-color round trip. They do not change expected material behavior.

AWE adoption and consumer output are recorded separately in its component record
and the [application workflow ledger](application-migration-workflows.md). Other
consumer pins remain independent. Transmission-factor animation, private-corpus
fidelity, full GUI/lifecycle acceptance and all remaining migration/release gates
remain open.
