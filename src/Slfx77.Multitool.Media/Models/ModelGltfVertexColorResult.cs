using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Separates primary-color storage conversion from unresolved material-dependent shading fidelity.</summary>
internal sealed class ModelGltfVertexColorResult
{
    /// <summary>Retains compact admission evidence and an optional newly owned vertex-color array.</summary>
    /// <param name="sourceAttributeIndex">The explicit source stream ordinal, or null for legacy behavior.</param>
    /// <param name="colors">
    ///     The privately owned applied output, or null during planning, legacy behavior or unsupported
    ///     admission.
    /// </param>
    /// <param name="colorEncoding">The encoding to use when applying the returned colors.</param>
    /// <param name="limitationCode">An invariant unsupported-conversion reason, or null when supported.</param>
    /// <param name="storageFidelity">The independent storage conversion row, absent for legacy behavior.</param>
    /// <param name="shadingFidelity">The independently pending material/texture-dependent shading row.</param>
    /// <param name="clippedVertexCount">Visible vertices with at least one finite source component clipped for output.</param>
    /// <param name="clippedComponentCount">
    ///     Clipped component occurrences, counting mapped point tuples once per visible
    ///     vertex.
    /// </param>
    /// <param name="maximumSourceComponentChange">Maximum absolute clipping change before any RGB transfer function.</param>
    internal ModelGltfVertexColorResult(int? sourceAttributeIndex, Vector4[]? colors, SceneColorEncoding colorEncoding,
        string? limitationCode, ModelFidelityRow? storageFidelity, ModelFidelityRow? shadingFidelity,
        int clippedVertexCount = 0, long clippedComponentCount = 0, double maximumSourceComponentChange = 0)
    {
        SourceAttributeIndex = sourceAttributeIndex;
        Colors = colors is null ? null : Array.AsReadOnly(colors);
        ColorEncoding = colorEncoding;
        LimitationCode = limitationCode;
        StorageFidelity = storageFidelity;
        ShadingFidelity = shadingFidelity;
        ClippedVertexCount = clippedVertexCount;
        ClippedComponentCount = clippedComponentCount;
        MaximumSourceComponentChange = maximumSourceComponentChange;
        Fidelity = Array.AsReadOnly(new[] { storageFidelity, shadingFidelity }.OfType<ModelFidelityRow>().ToArray());
    }

    /// <summary>The source attribute identity, independent of any name or semantic label.</summary>
    internal int? SourceAttributeIndex { get; }

    /// <summary>Applied vertex-major linear RGB and unit-range alpha, or null when no output array has been produced.</summary>
    internal IReadOnlyList<Vector4>? Colors { get; }

    /// <summary>
    ///     FloatingPoint for explicit primary colors, or the unchanged legacy encoding when no primary stream is
    ///     selected.
    /// </summary>
    internal SceneColorEncoding ColorEncoding { get; }

    /// <summary>Whether storage conversion is supported; it does not establish shading parity.</summary>
    internal bool IsSupported => LimitationCode is null;

    /// <summary>An explicit unsupported interpretation or output-size reason.</summary>
    internal string? LimitationCode { get; }

    /// <summary>The storage-only fidelity row, independent of material-dependent error measurements.</summary>
    internal ModelFidelityRow? StorageFidelity { get; }

    /// <summary>The pending shading row that material lowering must resolve using actual texture and color values.</summary>
    internal ModelFidelityRow? ShadingFidelity { get; }

    /// <summary>Visible vertices with one or more clipped source components; repeated point mappings count separately.</summary>
    internal int ClippedVertexCount { get; }

    /// <summary>Clipped normalized source-component occurrences across visible vertices, including alpha.</summary>
    internal long ClippedComponentCount { get; }

    /// <summary>The largest absolute source-space clipping change, excluding transfer-function conversion and shading.</summary>
    internal double MaximumSourceComponentChange { get; }

    /// <summary>The fixed storage-then-shading row order, empty for unchanged legacy behavior.</summary>
    internal IReadOnlyList<ModelFidelityRow> Fidelity { get; }
}
