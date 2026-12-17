// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Owns completed normal and optional tangent-basis evidence under the declared arithmetic profile.</summary>
/// <remarks>No vertex decoding, morph sampling, skin-weight accumulation, Gram-Schmidt or pixel-error claim is inferred.</remarks>
public sealed class SceneDirectionTransportError
{
    /// <summary>Publishes completed immutable angular and conditioning evidence.</summary>
    /// <param name="normal">Inverse-transpose normal evidence.</param>
    /// <param name="tangent">Optional forward tangent evidence.</param>
    /// <param name="bitangent">Optional signed local cross-product forward evidence.</param>
    /// <param name="sourceCondition">Lower bound on the source runtime reciprocal infinity condition.</param>
    /// <param name="destinationCondition">Corresponding destination lower bound.</param>
    /// <param name="sourceSign">Proven source document-space determinant sign.</param>
    /// <param name="destinationSign">Proven destination comparison-space determinant sign.</param>
    internal SceneDirectionTransportError(SceneDirectionAngularError normal, SceneDirectionAngularError? tangent,
        SceneDirectionAngularError? bitangent, double sourceCondition, double destinationCondition,
        int sourceSign, int destinationSign)
    {
        Normal = normal;
        Tangent = tangent;
        Bitangent = bitangent;
        MinimumSourceReciprocalCondition = sourceCondition;
        MinimumDestinationReciprocalCondition = destinationCondition;
        SourceDeterminantSign = sourceSign;
        DestinationDeterminantSign = destinationSign;
    }

    /// <summary>Inverse-transpose normal direction, including determinant sign and normalization storage.</summary>
    public SceneDirectionAngularError Normal { get; }

    /// <summary>Forward tangent direction without premature normalization; null when no tangent was requested.</summary>
    public SceneDirectionAngularError? Tangent { get; }

    /// <summary>Forward signed cross(normal,tangent) direction; null when no tangent was requested.</summary>
    public SceneDirectionAngularError? Bitangent { get; }

    /// <summary>Source reciprocal infinity-condition floor after its scaled-double cofactor arithmetic.</summary>
    public double MinimumSourceReciprocalCondition { get; }

    /// <summary>Destination reciprocal infinity-condition floor under the named binary32 profile.</summary>
    public double MinimumDestinationReciprocalCondition { get; }

    /// <summary>Source document-world determinant sign, either negative one or positive one.</summary>
    public int SourceDeterminantSign { get; }

    /// <summary>Destination comparison-world determinant sign; ideal output reflections may change it.</summary>
    public int DestinationDeterminantSign { get; }
}
