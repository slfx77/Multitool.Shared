// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.Core.Models.Catalog;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Describes the registered Blender writer's static cut without locating or launching Blender.</summary>
internal static class ModelBlendFormatMetadata
{
    /// <summary>The immutable conditional table; actual admission and import checks remain source-specific.</summary>
    internal static ModelWriterFormatMetadata Description { get; } = new("Blender scene (.blend)",
    [
        new("execution", "Publishing a .blend file", "Requires Blender 5.0 or later at execution. Catalog and fidelity inspection do not launch Blender; this table does not establish that an executable is installed."),
        new("coordinates", "Declared source units, basis and requested scale", "Uses a metric scene and a scaled/rotated root while retaining unit and basis provenance. Per-document admission records the conversion and rounding."),
        new("geometry", "Supported source faces and point identities", "Builds linked meshes, hierarchy, per-loop attributes and welded point domains. Repeated-index faces are omitted with explicit fidelity rows; imported-file checks remain separate."),
        new("skinning", "Static skin and bind-pose data", "Retains complete influences. Rigid, projected and helper-node bind routes have separate conditions and measured/degraded outcomes; static admission is not animated-pose parity."),
        new("morphs", "Authored morph targets", "Packages absolute shape states. Animated playback remains outside this writer's current static cut."),
        new("material-preparation", "A source material declares RequiredPreparation", "Rejects admission, resolution and packaging until the reader completes the declared interpretation."),
        new("materials", "Supported lighting, blend, transmission and sampler inputs", "Compiles the implemented material recipes with conditional Exact, Approximated or Degraded rows. Unsupported source behavior and missing representations remain explicit; rendered parity is not inferred from a node graph."),
        new("images", "Supported source image representations", "Packages original or declared prepared images with their metadata. Import compatibility and actual rendered sampling remain separate checks."),
        new("animation", "Any source animation clip", "Reports the clip Dropped with later-cut(1b); the current importer does not create animation actions."),
        new("source-metadata", "Retained native fields and source provenance", "Carries supported source properties and package metadata separately from visual fidelity. The reader's source coverage is still required to identify unsupported input content.")
    ]);
}
