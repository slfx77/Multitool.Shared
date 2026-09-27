// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.Core.Models.Catalog;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Describes the registered Blender writer's implemented conditional behavior without locating or launching Blender.</summary>
internal static class ModelBlendFormatMetadata
{
    /// <summary>The immutable conditional table; actual admission and import checks remain source-specific.</summary>
    internal static ModelWriterFormatMetadata Description { get; } = new("Blender scene (.blend)",
    [
        new("execution", "Publishing a .blend file", "Requires Blender 5.0 or later at execution. Catalog and fidelity inspection do not launch Blender; this table does not establish that an executable is installed."),
        new("coordinates", "Declared source units, basis and requested scale", "Uses a metric scene and a scaled/rotated root while retaining unit and basis provenance. Per-document admission records the conversion and rounding."),
        new("geometry", "Supported source faces and point identities", "Builds linked meshes, hierarchy, per-loop attributes and welded point domains. Repeated-index faces are omitted with explicit fidelity rows; imported-file checks remain separate."),
        new("skinning", "Static and admitted animated skin data", "Retains complete influences. Animated affine helpers preserve full bind matrices and require exact normalized, nonrepeated positive lanes. Vertices sharing a source point must agree on position, morph position and ordered influence lanes. Static projection remains a separate conditional route; reader and rendered fidelity require their own evidence."),
        new("morphs", "Authored morph targets and admitted weight curves", "Packages stored relative or absolute shape states. Admitted native actions animate complete or independently keyed target weights and restore per-clip defaults; destination range and source-policy limits are enforced."),
        new("material-preparation", "A source material declares RequiredPreparation", "Rejects admission, resolution and packaging until the reader completes the declared interpretation."),
        new("materials", "Supported lighting, blend, transmission and sampler inputs", "Compiles the implemented material recipes with conditional Exact, Approximated or Degraded rows. Unsupported source behavior and missing representations remain explicit; rendered parity is not inferred from a node graph."),
        new("images", "Supported source image representations", "Packages original or declared prepared images with their metadata. Import compatibility and actual rendered sampling remain separate checks."),
        new("animation", "Complete clips within native channel and payload limits", "Creates editable native transform, Euler, morph, matrix and qualified quaternion/B-spline actions with per-clip rest restoration. Raw cubic and Hermite quaternion curves retain source signs and amplitudes under bounded normalization admission. Measured Gamebryo counter-warp uses certified source-signed component cubics. Numeric controller clocks use shared retiming over an explicit playback duration, retaining original clock descriptors and raw quaternion components. Matrix clocks preserve source key selection, signed reached domains and mixed segment interpolation without TRS decomposition. Material factor, texture-layer transform and inherited node-visibility property channels play as native node-tree and object actions across every material color variant, with rest restoration between clips; ambient color, specular color without a lit specular response (unlit, Lambert or a blend drawn with the unlit color) and parallax or environment layer transforms refuse. PC Float32 Gamebryo Squad rotations become component-LINEAR quaternion keys under the Core Squad certificate's 0.1-degree bound, with positive consecutive dot products and key spacing Blender resolves, and retain their policy and inner points as metadata; the Xbox 360 estimate policy refuses. Unsupported typed clips refuse the export; unsupported legacy clips retain explicit whole-clip Dropped rows."),
        new("source-metadata", "Retained native fields and source provenance", "Carries supported source properties and package metadata separately from visual fidelity. The reader's source coverage is still required to identify unsupported input content.")
    ]);
}
