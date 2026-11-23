namespace Slfx77.Multitool.Media.Models;

/// <summary>A complete draw's normal outcome, paired with its workspace instance and sampled pose metadata.</summary>
/// <param name="Status">Defined, surface-derived, unlit, unsupported source policy, or the first vector/map failure.</param>
/// <param name="ReferencedVertexCount">Unique vertices addressed by at least one source index.</param>
/// <param name="SingularVertexCount">Referenced vertices with a singular map.</param>
/// <param name="IllConditionedVertexCount">Referenced vertices rejected by the explicit condition threshold.</param>
/// <param name="UndefinedVectorVertexCount">Referenced vertices without a finite nonzero transformed direction.</param>
/// <param name="FirstAffectedVertexIndex">The first failing original vertex index, or -1 when none failed.</param>
/// <remarks>
///     Counts exclude unused vertices and repeated indices. Any failure zeros the entire draw's normal buffer.
///     Unsupported source policies affect all referenced vertices without classifying their maps or vectors as invalid.
/// </remarks>
public readonly record struct SceneNormalDiagnostic(
    SceneNormalStatus Status,
    int ReferencedVertexCount,
    int SingularVertexCount,
    int IllConditionedVertexCount,
    int UndefinedVectorVertexCount,
    int FirstAffectedVertexIndex)
{
    /// <summary>The number of distinct referenced vertices affected by a vector, map or unsupported source policy.</summary>
    public int AffectedVertexCount => Status is SceneNormalStatus.UnsupportedSourceTangents or
        SceneNormalStatus.UnsupportedSourcePresentation
        ? ReferencedVertexCount
        : SingularVertexCount + IllConditionedVertexCount + UndefinedVectorVertexCount;
}
