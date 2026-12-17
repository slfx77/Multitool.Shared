// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Catalog;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Describes the registered GLB writer's implemented admission rules without constructing a model plan.</summary>
internal static class ModelGlbFormatMetadata
{
    /// <summary>The immutable conditional table; it does not classify any particular source feature.</summary>
    internal static ModelWriterFormatMetadata Description { get; } = new("Binary glTF (GLB)",
    [
        new ModelStaticAdmissionRule("execution", "Writing an admitted document",
            "Managed preparation and GLB output; no external executable is required."),
        new ModelStaticAdmissionRule("coordinates", "Declared source units, basis and requested scale",
            "Admits the supported coordinate conversion and records provenance and rounding. Unknown or unsupported coordinate interpretation remains explicit in the plan."),
        new ModelStaticAdmissionRule("geometry", "Selected drawn primitives",
            "Lowers supported geometry, texture coordinates, normals and colors with per-feature fidelity rows. Original face records and arbitrary attribute payloads are not embedded as duplicate source arrays."),
        new ModelStaticAdmissionRule("transforms", "TRS or supported static affine node transforms",
            "Preserves node identities; supported affine transforms use measured helper-node lowering. Singular or ill-conditioned transforms and unsupported animated affine bases prevent output."),
        new ModelStaticAdmissionRule("cameras", "Authored perspective and orthographic definitions",
            "Retains camera indices, placement bindings, scoped extras and double-precision lenses, including absent aspect or far-plane fields. Coordinate conversion scales clip distances and orthographic magnitudes once; camera-only documents can be written."),
        new ModelStaticAdmissionRule("skinning", "Used skin palettes and supported geometry",
            "Preserves original joint ordering, authored inverse binds and complete influence sets. Joint-local identity binds receive an explicit conversion row."),
        new ModelStaticAdmissionRule("material-preparation", "A source material declares RequiredPreparation",
            "Rejects output until the reader completes the declared interpretation; a portable material summary does not satisfy that requirement."),
        new ModelStaticAdmissionRule("materials", "Prepared material layers and render state",
            "Admits supported samplers, maps and blend recipes. Phong/Blinn-Phong to metallic-roughness lighting is Degraded; image-dependent transformations can remain pending until fidelity resolution."),
        new ModelStaticAdmissionRule("images", "Images used by selected draw resources",
            "Uses supported original or declared derived representations and bounded pixel preparation. Unsupported layouts or precision remain explicit limitations; source bytes alone do not establish decodability."),
        new ModelStaticAdmissionRule("animation", "TRS and morph tracks with supported clip intervals",
            "Retains standard keys, interpolation and cubic tangents. Matrix tracks, affine bases, presentation-only clips, flipbook visibility and an authored duration differing from the last standard key require further lowering and prevent output."),
        new ModelStaticAdmissionRule("source-metadata", "Opaque native payloads and arbitrary source extras",
            "Excluded from GLB except camera, lens and camera-placement extras. Admitted typed presentation and bounded provenance/fidelity metadata are emitted; omitted features remain in the source document and receive report rows.")
    ]);
}
