# Blender exact-source carriers, version 1

The carrier component is based on `570b8665b7fc25301d8fe0858f264ea81b76e2bf` (includes canonical `358eff1d`).
Foundation granted the carrier, package snapshot and affected test paths through canonical INTER-SESSION.
The original snapshot grant is recorded at SHA256 `8d54614f26b69eba8ec02569dd0ef80578808b2d20be0e981a09045889fa6093`;
the two inherited managed-test repair claims are recorded at `a8364428a7a537e9c0a23cb02a05349b00de750dc52b037fa31d72f8894a3316`.
Component validation and remaining acceptance are distinguished below; no consumer pin changes are implied.

## Original source boundary

Every new package declares `sourceSnapshotSchemaVersion: 1` and
`sourceSnapshotPath: "source/model-document.json"`. The member is written before derived streams using
Core's existing `ModelDocumentJsonWriter.Write` on the exact immutable `request.Document` reference.
`FromPreparedPlan` retains `plan.Document`; native preparation creates a separate recipe/geometry owner.
Serialization occurs after preparation but does not serialize its projected document, buffers or native lanes.
The reader's retained ModelDocument is the boundary: data discarded before that object exists cannot be recovered.

### Capturing the external original in the admitted package read

`ModelPackageRequest` retains its existing nine-argument constructor and defaults. A separate ten-argument overload
requires all arguments and accepts nullable `Stream? sourceSnapshotOutput` last. Null disables the optional capture.
With a destination, `ModelPackageOperation` serializes the exact structure-validated `read.Document` through Core's
`ModelDocumentJsonWriter` immediately after its existing Conversion read, before `ModelBlendWriter.Plan`. Source,
companions, opaque identities, app options, requested native detail and cache all belong to that same admitted read.
Metadata remains the default native detail; this is independent of Conversion purpose. The optional output never comes
from a prepared document, package member, fidelity row or readback report. The separate Inspection/Full source oracle
remains useful but is not this same-request original snapshot.

This ordering matters for sources whose occurrence owners generate fresh GUID identities each time they are opened.
An independently reopened Conversion dump can contain different exact source references despite identical file bytes.
Do not normalize those identities or retrieve expected values from the package being checked. The pre-Plan capture is
independent of writer preparation/output, while reader correctness still needs its separate source-derived oracles.

The caller exclusively borrows a writable destination distinct from source, companions and package output. Capability
and identifiable FileStream input/output aliases are checked before probing or existing-output skips; direct input-stream
identity is refused before serialization. Filesystem links and opaque wrappers remain caller responsibilities under the
existing lexical path policy. No seek, truncation, second read or whole-output buffer is added. Valid distinct sinks stay
open on success and failure. An invalid alias of the owned input still follows ordinary input retirement: its source owner
is not converted into a borrowed-output owner. Sources and cache retain their existing failed-retirement accounting.

Snapshot serialization uses Core's segmented 64 KiB writes and final Flush within the existing admitted memory run.
The caller's estimate must account for normal read/companion work and streaming serialization; the package's existing
128 MiB aggregate cap is unchanged. Core's standalone dump has no independent total-output byte cap. Use a staged file
or a caller-bounded sink, not an unbounded production memory buffer. Cancellation and the memory watchdog are cooperative:
the operation cannot forcibly interrupt arbitrary synchronous caller Write/Flush code or close its borrowed stream.

Snapshot write/flush failure or cancellation stops before Plan and package publication. A failed source read produces no
snapshot. A writer refusal can leave complete snapshot bytes but no ZIP. An early existing-output skip leaves the snapshot
untouched; a racing-output skip can leave snapshot bytes but still does not qualify a new pair. Existing package outcomes,
partial accounting, cleanup failures and committed-output behavior on late cancellation remain unchanged.

Qualification requires **the same call's Converted outcome, exit zero, and successful caller-side staged-sidecar
publication**. Skipped/exit zero is insufficient. The BMT adapter must guard all input/package/sidecar collisions before
opening destructive outputs, keep old public sidecars intact on failure and discard only its owned unpublished stage.
The sidecar is committed after successful ZIP publication and sink flush/close. These are two separate file commits;
a valid ZIP may remain when sidecar publication fails or is canceled. Report that incomplete pair and fail the gate;
do not delete the valid ZIP as rollback or use a stale sidecar to turn it into acceptance.

The versioned dump preserves original/standard/derived images, legacy mips, palette entries and original/auxiliary
bytes, raw native state, missing-versus-empty distinctions, original geometry/skin lanes/legacy colors, metadata,
provenance and diagnostics. Core streams already owned buffers without whole-payload copies. Source strings retain
exact JSON text and malformed UTF-16 through its explicit encoding contract. This is recoverable exact source
values, not a supplied typed ModelDocument deserializer or automatic restoration of native Blender behavior.
No Core, GLB, native preparation or source-generation code is changed.

The optional image-role DTO expansion was preserved, then removed from the active candidate to avoid parallel
exhaustiveness contracts. Its source copies, base/current hashes and tracked diff are under BMT
`TestOutput/adopted-plan-20261005/shared-coordination/image-retention-candidate/`.
Manifest SHA256: `05d6ae5254f30b0732fd1d3dd4dea34f6ee4a2da53bb2d983af101b6f9daf0fb`.
Tracked diff SHA256: `46861bec6b1121cc2dc39244bf0288928803a29886eb0b6fa54405e1145dfa25`.
Unused palette/native DTO claims were released without edits.

## Saved representation and bounds

Scene `mt_source_carrier` names a fake-user Blender Text index with schema
`multitool.blender-source-carrier/1`. It records every original ZIP member path, byte length, SHA256 and ordered Text
chunk identities. Each fake-user Text chunk contains strict base64 of at most 65,536 original bytes. The importer
reads original ZIP bytes, independently of its modified manifest or native meshes. Native material variants and
canonical packed images also use fake users so unused surfaces/images persist without invented mesh bindings.

The C# package writer streams its manifest and source dump through borrowed destinations sharing one aggregate
128 MiB uncompressed-byte allowance. Name/count checks precede file creation; per-entry and aggregate chunk/index
checks precede writes. Limits are 16,384 members, 16,384 chunks, 1,024 characters per member identity, 4 MiB manifest,
and a conservative 4 MiB index bound. Cancellation propagates; existing failure cleanup retires partial files and
existing destinations remain protected. Oversize input fails explicitly rather than dropping retained fields.
The source dump has bounded 64 KiB physical writes and segmented strings/bytes. The package adds no whole-source
copy; selected native image serialization keeps its existing behavior.

Importer checks the same domain before native construction. Retained Text base64 may approach 171 MiB plus native
Blender/index overhead. Base64 inside the exact source dump also counts against package bytes; originals duplicated
by selected native payloads count again. Actual Blender overhead and peak memory remain unqualified.
Readback checks member/chunk identities, strict types, lengths, hashes, fake users and aggregate limits. Text bounds
count line separators before allocating `as_string()`. Source-file comparison streams 64 KiB chunks through EOF.
Optional source JSON inspection is capped at 4 MiB; optional numeric package expansion is capped at 1,048,576
components and 16 MiB of joined streams. Omitted displays are labeled. Large snapshots remain byte-comparable
without expansion into Python objects. Native material group traversal is capped at depth eight and 4,096 visits.

## Fidelity and independent acceptance

Document `sourceCarrier` is Metadata / `source-carrier-v1`; primitive `topology/source` is Metadata /
`geometry-source-carrier-v1`; material `sourceCarrier` is Metadata / `material-source-carrier-v1`; each typed
palette's `source/palette` is Metadata / `palette-source-carrier-v1` (until 2026-10-08 it kept the GLB writer's
Dropped / `source.palette-provenance-omitted` row although the snapshot retained the palette).
A repeated-vertex face is separately Degraded / `faces-repeat-vertex`: Blender still omits that native face, while
original ordered corners and attributes survive in source values. Exact metadata never certifies native geometry,
shading or renderer parity. Existing strict native/rendering gates remain independent.

`tools/blender/readback.py --blend saved.blend --out receipt.json --expect-source-dump original.json`
compares recovered snapshot bytes against a separately captured original dump. Optional `--expect-source-package`
checks every native package member too, and `--include-values` enables bounded literal inspection. Errors produce
receipt failures and exit code 3. Native checks inspect persistent unused owners, packed image bytes, real material
node/group image pointers and source bindings, and mesh material bindings. These checks are not full shader parity.
Required native binding occurrences come from source layers, or portable slots when no source declaration exists.
Missing images have no required native pointer; portable aliases beside a source declaration remain source-only.
Every required occurrence consumes a real matching sampler root, including repeated identical bindings. A retained
claim without matching image pointers cannot satisfy it. Missing nodes, empty trees and null pointers are failures.
This verifies resource occurrence identity, not shader role/socket wiring, UV math or equivalent coordinated rewiring.

The explicit integration fixture captures original.json from the original document before writer.Plan(), writes the
package and .blend independently, then reopens every baseline/mutation file. Literal assertions cover nonrepresentable
ordered faces/corners, domain attributes, unused point identity/resources, source identity, original/standard/derived
images, unused palette/table bytes, raw native bytes and legacy colors distinct from selected native colors. A portable
control separately checks all six original skin slots including zero-weight slots.

Twenty-three saved-file mutation controls include same-count package corner swaps, face/corner values, unused surface maps,
selected image bytes, scene identity, deleted unused owners, an actual unused material image-pointer swap, an invented
mesh binding, an aggregate overflow and duplicate chunk, plus original-snapshot corners/attributes/image/palette/raw
native/legacy color/identity changes. Four of the twenty-three controls delete a required unused texture node, clear its
tree, clear its image pointer, and swap same-count image pointers between materials. These four preserve all carrier
bytes and require a specific missing-binding failure. Four literal selection checks preserve source-over-portable
precedence, source-only aliases, missing-image behavior and repeated occurrence counts. Source mutations change literal
bytes without incidental reformatting and update the carrier's own SHA. The separate original.json oracle must still
reject them. This is synthetic coverage, not a retail Shadowkey result.

## Recorded validation and open gates

On the earlier 17-file revision3 candidate, Full builds passed with the historical runtime/test warning counts
103/112 and zero errors. Fifty-four affected Python tests and 104 focused managed cases passed. Real Blender 5.1
export/reopen plus the original nineteen saved-file mutations passed as one explicit case, with zero skips and
unchanged source/producer/consumer hashes. The run was admitted at 6.29 GiB free. BMT receipts are under
`TestOutput/adopted-plan-20261005/carrier-{python-2,build-full-2,build-full-3,focused-2,saved-1}/`.

Full-module revision3 execution passed 1,394 cases and failed two inherited-source tests; 34 explicit cases were
excluded. The MTP JUnit reporter represented those exclusions as empty cases without skip markers. Preserve the
original receipt and use `carrier-module-1/counts-and-diagnosis-correction.json` for reconciled executed/excluded
counts. Source-history agreement is not a separately executed baseline. The architecture detector's qualified alias
handling and the duration test's two distinct refusal boundaries are coordinated test-only repairs.

The final nineteen-path revision5 passes Full compilation with 112 existing test warnings and zero errors; unchanged
runtime inputs retain the qualified 103-warning Full build. Five new scanner-loop analyzer findings in revision4 were
removed without suppressions. Its 70 inherited-test repair cases passed before that source-equivalent loop rewrite;
the final full-module run includes those cases and passes **1,446 executed cases, zero failures**, with **34 explicit
integration cases excluded** (1,480 registered). Runner summary and exclusion names are reconciled against JUnit.

The separate final Blender 5.1 run passes the one explicit carrier case with **23 saved/reopened mutation controls and
four literal selection checks**, zero skips. It was admitted at 8.09 GiB free with the 6 GiB gate. Source and all
producer/consumer payload hashes match before and after both runs. The Blender executable SHA256, observed before
and checked after execution, is `b952b58cafe44050ae016bda94c91de0968b028b1c7082a824d7087985619642`.
Final build-source snapshot SHA256 is `2f32c9e02d2b8b73b13f9c2b11ad93818c7035a471f3a473e4b2786a96f7af0c`.
Receipts: BMT `TestOutput/adopted-plan-20261005/carrier-{build-full-5,module-2,saved-2}/`; all previous failure receipts
remain preserved. The fixtures clean up their temporary `.blend` files after assertions; the retained execution
receipt proves the bounded checks, not a permanently retained retail output.

Retail source preservation, the other explicit saved-file/native cases, actual peak memory and current-tip consumer
qualification remain separate unfinished gates. These component results do not establish complete Blender or renderer
acceptance. No consumer pin, native conversion admission or renderer path changed.

## Main-session validation recipe

Run through current Shared coordinator/admission with matching analyzer profiles. First syntax-check without bytecode:

```powershell
python -B -c 'import ast,pathlib; paths=["src/Slfx77.Multitool.Media.Blender/Python/import_model.py","tools/blender/readback.py"]; [ast.parse(pathlib.Path(p).read_text(encoding="utf-8"),filename=p) for p in paths]'
python -B -m unittest discover -s tests/Slfx77.Multitool.Media.Blender.Tests/Python -p 'test_*.py'
```

After a fresh matching-profile Media.Blender.Tests build, use these MTP class filters:

```text
--filter-class Slfx77.Multitool.Media.Blender.Tests.BlendAdmissionImporterParityTests
--filter-class Slfx77.Multitool.Media.Blender.Tests.BlendAdmissionGeometryRowTests
--filter-class Slfx77.Multitool.Media.Blender.Tests.BlendAdmissionMaterialRowTests
--filter-class Slfx77.Multitool.Media.Blender.Tests.BlendSourceCarrierTests
--filter-class Slfx77.Multitool.Media.Blender.Tests.BlendPackageDeterminismTests
--filter-class Slfx77.Multitool.Media.Blender.Tests.BlendPackageManifestTests
--filter-class Slfx77.Multitool.Media.Blender.Tests.BlendPackageLifetimeTests
```

Declared source-expanded counts for the first four classes are **12 + 17 + 54 + 7 = 90**; determinism has five cases.
Manifest and lifetime classes add five and four declared cases, respectively: **104 focused cases** in total.
Counts describe declarations, not execution. Manifest/source-generation round-trip, determinism, cancellation, cleanup
and full project regression remain required after package format additions. Entry order now has the source snapshot
at index one, before primitive streams; the granted determinism test now checks that order explicitly.

With absolute `MULTITOOL_BLENDER_PATH`, run the saved-file gate under main-owned memory/process coordination:

```text
--filter-class Slfx77.Multitool.Media.Blender.Tests.BlendSourceCarrierIntegrationTests --explicit on
```

It declares one explicit case containing twenty-three saved-file controls and four literal selection checks, not
twenty-seven xUnit cases. Without the executable it skips explicitly and acceptance remains pending. Preserve prior
failures and bind each new result to the matching source snapshot, payload and Blender executable hashes.
