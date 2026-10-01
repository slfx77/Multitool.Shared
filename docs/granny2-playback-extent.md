# Granny 2 playback extent

Canonical Shared `05833529` fixes the omitted raw Granny 2 duration in Core and
Blender. Both use `SceneClockConversion.MatrixSourceExtent`; original controls,
empty generic key arrays and zero generic track duration remain unchanged.

The helper takes the maximum original terminal knot among non-singleton
translation, rotation and scale channels. It ignores the generic quadratic
duration policy for raw Granny 2. Singleton and absent channels do not establish
a finite source-time limit and contribute zero. Ordinary matrices, legacy
quadratic matrices and Granny 1 retain their existing extent rules.

The result is a candidate endpoint. It cannot authorize holding a shorter channel
or filling a positive source-time prefix. `SceneGranny2SourceWindows.Partition`
still rejects reached times outside any channel. Explicit clock periods and
Blender's existing authored-duration precedence, including zero, are preserved.

Full isolated builds pass: Core/tests have 197/313 existing warnings and
Blender/tests 109/112, with zero errors or new findings. All 58 Core and 50 Blender
focused cases pass, including 17 new cases. These checks include actual
writer-plan and package-manifest refusal of raw animation, retention of neighboring
clip identities, duration/clock behavior, mixed source extents and cancellation.
They do not establish complete animated export or application adoption.

[Exact validation and scoped callable review](validation/granny2-playback-extent-20261001.json).
Existing output directories were reused; no backup or payload copy was made.

## Next integration

The existing comparison entry point is
`SceneHierarchyArithmeticCertificate.EncloseSourceWorlds`. Its source input must
come from the actual document/clip, not an assumed all-native forest:

- Merge raw tracks' source partitions into common output cells. Use each track's
  exact mapped times with `SceneGranny2SrtBounds.EncloseDefined`. Absent tracks
  retain `node.Granny2Transform`; present empty tracks still run finalization.
- Match `ScenePoseEvaluator.ComposeWorlds`: a rigid attachment's selected palette
  composite is its complete world; native frames execute their original dispatch;
  ordinary/Granny 1 roots retain locals; other children use the existing Float32
  or Granny 1 PC53 products and animated overrides.
- Match `SceneSkinComposition.Compose`: joint-local identity uses joint world;
  inverse-bind with a current Granny 2 frame uses its flags/precision; other
  inverse-bind products use the ordinary Float32 schedule. Existing validation
  makes the selected rigid joint the immediate parent.
- Supply static ordinary local envelopes from the actual node. Animated ordinary
  locals require their existing enclosure provider. The writer must supply
  destination factor envelopes covering its actual emitted buffers over the same
  cell, including storage, snapping and helper order, plus the existing output
  transform. Bound aggregate cell/node visits before allocation.

Complete source admission also needs a documented transform arithmetic argument.
With actual stored Float32 frame, parent and inverse-bind provenance, the current
transform schedule multiplies two stored operands before retained sums and the
next store. Its nonzero x87 intermediates therefore remain on a grid no finer
than `2^-298`, excluding PC24's binary64-subnormal hole. This argument does not
apply to arbitrary real-valued envelope contents; finite endpoint/store checks
and provenance must be enforced by the adapter. It must also enclose the animated
track's local composite, which the evaluator executes before world dispatch even
when a later branch ignores that local matrix.

That adapter, actual destination callbacks, normal-loss bounds, independent
animated writers and consumer/render acceptance remain unfinished. Existing raw
writer refusals stay in place until the complete conversion path is integrated.
