# GLB playback timeline

`ModelGlbWriter.WriteAsync(request, timeline, cancellationToken)` accepts the
existing `SceneAnimationTimeline` bound to the plan's exact original document.
The ordinary overload and all other writers keep their existing contracts. The
third argument is required on the timeline overload so existing calls with an
untyped `default` cancellation token remain unambiguous.

The writer first completes ordinary rest and per-clip qualification. An additional
structural check compares the original and actual lowered graphs. Every rendered
instance's complete transform and skin dependencies must be driven by at most one
selected source clip, with the same identity on both sides. This includes ancestors,
palette joints and appended helper channels. A different clip may animate another
independent instance. Each positive contribution must have weight one and an explicit
finite interval contained in its certified clip window. Zero-weight selections stay
in the policy; selected clips without an output animation are refused rather than
silently removed.

Under these restrictions, each combined rendered pose is one already-qualified
single-clip pose, or rest, at an independently wrapped or clamped time. Existing
position and normal bounds apply unchanged. No new keys, sampler clock, numerical
tolerance or conversion retry is introduced by this check. Coupled hierarchies,
partial-weight blends and unsupported channel/presentation semantics remain explicit
failures before output publication. Original source metadata is not executed as
if it described the lowered hierarchy.

Root extras contain `multitoolAnimationTimeline` version 1:

```json
{
  "version": 1,
  "sourceAnimationCount": 4,
  "animationCount": 2,
  "clips": [
    {
      "sourceClipIndex": 3,
      "animationIndex": 1,
      "intervalEndSeconds": 2.0,
      "loop": true,
      "weight": 1.0
    }
  ]
}
```

`animationIndex` comes from the writer's final animation map, including animation
compaction and pointer-only clips. `sourceClipIndex` is retained provenance, not
an index into the imported scene. Names never identify clips. Row order, intervals,
loop choices and weights are preserved. An empty array explicitly selects rest.
The policy shares the existing four MiB root metadata budget and 4,096-selection
limit.

After `SceneGlbImporter.Read`, `SceneGlbTimelineReader.Read` returns a timeline bound
to that imported document's ordinary output clips. It only reads the exact
`glTF.extras` envelope, validates the actual animation count, rejects duplicate or
missing mappings, and rejects competing legacy policies or native sidecars that
would reinterpret output clip order. Unknown revisions fail explicitly. Native
Granny source carriers remain separate nonexecuting provenance.

This policy requires a compatible consumer. Ordinary glTF viewers still expose the
individual clips and are not promised simultaneous autoplay. The output fidelity
report states that limitation explicitly. AWE uses the shared reader for this
policy and retains its existing legacy timeline reader for previous outputs.

Implementation and synthetic checks are separate from real-game, visual and
release acceptance; current evidence is recorded in `WORKING-STATE.md`.
