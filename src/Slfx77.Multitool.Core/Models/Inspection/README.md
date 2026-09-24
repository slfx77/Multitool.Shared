# Model inspection

`ModelInfoOperation` implements `IExecutableOperation<ModelInfoRequest, ModelInfoResult>`.
Applications compose their existing `ModelSourceRegistry`, `ModelWriterRegistry`
and the shared `ModelMemoryGate`; Processing supplies the real host observer through
`ModelProcessMemoryObserver.CreateGate()`. There is no CLI, UI, decoder or tool-launch
dependency in Core.

The request borrows one `ModelInputItem` from the existing source snapshot. Supply a
fresh cache factory, the same explained full-read memory estimate used for conversion,
and any application read options or companion resolver. Keep all existing source and
companion leases until execution finishes and any returned failed-disposal handles
are retired. Inspection uses the conversion operation's read/validation/retirement
implementation. One operation instance rejects overlapping calls and reused caches.

Readers opt in with `SupportsInspectionWithoutPixelDecoding`. Its default is false.
When `ModelReadContext.Purpose` is `Inspection`, read the complete geometry and source
metadata, retain encoded image content, and do not decode pixels. If a source variant
cannot satisfy that contract, throw `NotSupportedException`; do not silently perform
conversion instead. Existing conversion calls retain `ModelReadPurpose.Conversion`.

If texture choice or material behavior depends on deferred reader preparation,
retain a `SceneMaterialPreparationRequirement` on `SceneMaterialSource.RequiredPreparation`.
Its invariant code and reason are bounded to 128 and 4,096 UTF-16 characters.
Structural validation and scene composition preserve the requirement; a material
summary does not resolve it. `SceneValidation.RequirePreparedMaterials` rejects
such documents before consumption. Both Shared writers apply this guard to
planning, resolution and output, including direct Blender packages. They do not
interpret an ordinary opaque summary as verified source behavior. Readers must
complete the actual interpretation before producing a usable material.

Inspection retains these requirements by original material ordinal even when no
writer is selected. Text includes `material[index].preparation`; JSON includes
the optional `materialPreparation` array only when requirements exist. Existing
output fields are unchanged. At most 65,536 rows and 16 MiB of code/reason
characters are retained, without decoder, image or source ownership.

The operation probes bounded content, enforces full-read memory admission, validates
the source census and structure, and invokes each selected writer's `PreflightAsync`
and pure `Plan`. It never invokes `WriteAsync` or launches a writer. Pixel-dependent
fidelity remains explicitly pending. A failed writer plan does not suppress successful
plans or the model summary. Optional writer settings use `ModelConvertOptions`; null
selects every registered writer with defaults, and an empty list selects none.

Results retain metadata and bounded coverage/fidelity rows. They do not retain model
geometry, image bytes, animation keys, native payloads, writer plans or environments.
Source point and face counts are taken from primitive definitions, preserving unused
point-domain entries and source polygons without multiplying scene instances. An
explicit Joint role determines skeleton presence. The current animation vocabulary
reports clips; unsequenced expression morph targets do not establish animation.

`ModelInfoTextFormatter.Write` writes invariant fields and five-field texture rows.
Texture names or compression labels containing whitespace are JSON-quoted. Unknown
fields are `?`; an explicitly missing image is `name missing`. Unknown unit provenance
is printed as Unknown even if the arithmetic fallback is one. Verbose output adds
source metadata and every fidelity row.

`ModelInfoJsonFormatter.Write` writes one `multitool.mesh-info/1` object to a borrowed
`Utf8JsonWriter`, including exact source occurrence/provenance, explicit unknowns,
writer failures and memory observations. Verbose output includes the complete source
census and fidelity rows. Generated serialization metadata avoids runtime reflection;
arrays are flushed incrementally. Both formatters preserve caller ownership and
propagate output failures and cancellation. `ModelConvertTextFormatter` supplies the
same shared conversion summary and line-escaping behavior to GUI/CLI adapters.

`ModelTextureInspector` inspects original descriptors or legacy PNG headers without
decoding or copying encoded image buffers. Read-only encoded spans are available for
bounded adapter scans. Containers, platform layout and BC1 level offsets remain reader
responsibilities; Media's `Bc1BlockInspector` accepts an exact linear level-zero slice
and checks actual transparent selectors, including partial block edges. Source
descriptors must declare the resulting stored channel set. Typed palettes, unsequenced
pose/property-track contracts and actual reader/consumer adoption remain separate work.
