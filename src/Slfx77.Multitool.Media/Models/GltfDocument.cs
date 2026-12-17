using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>An assembled glTF intermediate with its application-supplied source and rendering intent.</summary>
/// <remarks>
///     This is a glTF boundary, not a format-neutral parser model. The model retains its complete node,
///     skin, animation, morph, material and extension graph. The caller owns it and must not mutate it
///     during export. Source labels describe provenance without changing or replacing native extras.
/// </remarks>
public sealed class GltfDocument
{
    /// <summary>Retains the assembled model without copying or simplifying its geometry or metadata.</summary>
    /// <param name="model">The complete application-assembled glTF model.</param>
    /// <param name="sourceFormat">Application-defined parser or source-family identifier.</param>
    /// <param name="sourceName">Display label for the source document.</param>
    /// <param name="intent">Rendering policy already applied by the application's adapter.</param>
    public GltfDocument(ModelRoot model, string sourceFormat, string sourceName, GltfExportIntent intent)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceFormat);
        ArgumentNullException.ThrowIfNull(sourceName);
        if (!Enum.IsDefined(intent))
        {
            throw new ArgumentOutOfRangeException(nameof(intent));
        }

        Model = model;
        SourceFormat = sourceFormat;
        SourceName = sourceName;
        Intent = intent;
    }

    /// <summary>Attaches the immutable conversion report for a certified animation-only builder without copying the graph.</summary>
    internal GltfDocument(ModelRoot model, string sourceFormat, string sourceName, GltfExportIntent intent,
        ModelFidelityReport animationFidelity) : this(model, sourceFormat, sourceName, intent)
    {
        ArgumentNullException.ThrowIfNull(animationFidelity);
        AnimationFidelity = animationFidelity;
    }

    /// <summary>The caller-owned glTF graph, including all application-defined extras and extensions.</summary>
    public ModelRoot Model { get; }

    /// <summary>The parser or source-family identifier supplied by the application.</summary>
    public string SourceFormat { get; }

    /// <summary>The source document's display label.</summary>
    public string SourceName { get; }

    /// <summary>The rendering policy already applied before final encoding.</summary>
    public GltfExportIntent Intent { get; }

    /// <summary>Scoped numeric animation-lowering evidence, or null when the legacy builder performed no certified lowering.</summary>
    /// <remarks>This report does not claim complete material, geometry or native-sidecar interchange fidelity.</remarks>
    public ModelFidelityReport? AnimationFidelity { get; }
}
