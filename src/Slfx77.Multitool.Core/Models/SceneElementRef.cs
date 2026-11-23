namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains exact nested element indices within one immutable document.</summary>
/// <remarks>The containing document supplies identity. Source generations and display names do not replace indices.</remarks>
public sealed record SceneElementRef
{
    /// <summary>Validates index shape without requiring or retaining a live document.</summary>
    /// <param name="kind">The document domain.</param>
    /// <param name="index">
    ///     The top-level domain index; for primitives and morphs this is the mesh index. Null only for
    ///     Document.
    /// </param>
    /// <param name="primitiveIndex">The primitive within the mesh, required only for Primitive or MorphTarget.</param>
    /// <param name="morphTargetIndex">The target within that primitive, required only for MorphTarget.</param>
    /// <exception cref="ArgumentException">The domain is unknown or its required index shape is inconsistent.</exception>
    public SceneElementRef(SceneElementKind kind, int? index = null, int? primitiveIndex = null,
        int? morphTargetIndex = null)
    {
        if (!Enum.IsDefined(kind) || index < 0 || primitiveIndex < 0 || morphTargetIndex < 0 ||
            kind == SceneElementKind.Document != index is null ||
            kind is SceneElementKind.Primitive or SceneElementKind.MorphTarget != primitiveIndex.HasValue ||
            kind == SceneElementKind.MorphTarget != morphTargetIndex.HasValue)
        {
            throw new ArgumentException("The element reference has an unknown domain or inconsistent index shape.",
                nameof(kind));
        }

        Kind = kind;
        Index = index;
        PrimitiveIndex = primitiveIndex;
        MorphTargetIndex = morphTargetIndex;
    }

    /// <summary>The typed element domain.</summary>
    public SceneElementKind Kind { get; }

    /// <summary>The exact top-level index, or null for the document itself.</summary>
    public int? Index { get; }

    /// <summary>The exact nested primitive index when applicable.</summary>
    public int? PrimitiveIndex { get; }

    /// <summary>The exact nested morph target index when applicable.</summary>
    public int? MorphTargetIndex { get; }
}
