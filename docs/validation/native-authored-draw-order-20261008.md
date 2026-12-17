# Native authored draw ordering — October 8, 2026

Canonical Shared implementation: **0070deaf0f0b094254f89f94d525764dc3312bdd**.
The [machine receipt](native-authored-draw-order-20261008.json) records 23 source hashes,
four actual Windows payload hashes, build logs and bounded GPU evidence.

Shared now executes the existing `SceneDrawOrder` declaration for opaque and masked
world surfaces. Signed priority precedes the group's authored, front-to-back or
back-to-front sort. Undeclared surfaces retain priority zero and authored order;
conflicting rules at one priority fail admission. Sky and nonopaque ordering remain
unsupported. Other unsupported raster declarations remain rejected.

Core and Media retain separately admitted source materials through ordinary pose,
coherent sample and presentation preparation, including rest bounds. This does not
broaden coordinate or skin admission. Native preparation performs capability checks
before selecting that material-retention path. Original materials, geometry, nodes
and primitive identities remain intact.

Raster inspection submits each candidate's original primitives in the same order.
At identical rendered depth, separate-node results prefer the last drawn surface,
while retaining all hits for cycling. Existing external-hit preference, distance
ordering and undeclared-scene behavior remain. No depth tolerance was introduced.
Optional ordering and reusable inspection storage cost nine additional bytes per
draw instance; ordinary scenes retain their existing 38-byte payload budget.

Validation:

- Full Core test build: **320 warnings, zero errors**; **47** affected source-space
  and presentation checks pass.
- Final Full incremental native-policy build: **41 warnings, zero errors**;
  **222** focused checks pass. After repairing an introduced equality diagnostic,
  the affected **35** inspection checks pass again; these are included in the 222.
- Full x64 Windows gallery build: **919 warnings, zero errors**. Existing diagnostic
  debt remains, including the unchanged nested expression moved in `SceneDrawOrder`.
  No introduced final findings were identified.
- Actual native raster probe: **27 cases and 592 checks pass**, including six new
  ordered-surface cases. Fixed red/green pixel expectations and original picked
  identities agree for opaque, masked and separate-node coplanar surfaces with
  reversed and swapped priorities. All eight source leases and graphics leases
  release; normal closure reports **exit 0**, with empty stderr.

Actual GPU captures, reviewed visually:

| Priority arrangement | Rendered winner | First picked original node |
| --- | --- | --- |
| Red after green | [Red capture](../../TestOutput/ordered-surfaces-20261008/gpu/draw-order-cross-node-reversed.png) | 0 |
| Green after red | [Green capture](../../TestOutput/ordered-surfaces-20261008/gpu/draw-order-cross-node-swapped.png) | 1 |

The first portable build's test index-type error and the subsequent analyzer
corrections remain recorded. Local logs, trace, readback evidence and six small
PNGs total approximately **0.78 MiB**. No corpus or executable payload was copied.

**Consumer integration remains open.** NMT retains its recorded Shared pin
`1129b70e`. Its ranked DDM compatibility renderer also applies source-normal
offsets and view-dependent depth separation; ordering alone does not replace that
behavior. Those models remain on the existing compatibility path. This component
does not establish real-game ranked parity, pointer-gesture acceptance, broader
animation/material fidelity, platform publishes or release readiness. The complete
six-milestone program and TB1–TB6 remain active.
