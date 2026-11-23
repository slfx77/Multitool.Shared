// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>A layer's tint of its base color input: a constant color or a vertex color, multiplied or interpolated.</summary>
/// <remarks>
///     With t the vertex selection's value when present (lanes it does not select read as one), else
///     <see cref="Color" />: Multiply gives rgb = s.rgb t.rgb and Lerp gives rgb = s.rgb + (t.rgb - s.rgb) t.a; alpha is
///     never changed. A Lerp with t.a = 0 leaves the color exactly as sampled. Starfield's shader linearizes a vertex
///     tint but not the constant one (RE-SF1): a reader declares the former with
///     <see cref="SceneVertexAttributeSelection.DecodeSrgb" /> and the latter as the value the engine uploads.
/// </remarks>
public sealed record SceneMaterialLayerTint
{
    /// <summary>Retains an exact tint declaration.</summary>
    /// <param name="color">The finite constant tint, in the evaluation's linear domain.</param>
    /// <param name="operation">How the tint combines with the sampled color.</param>
    /// <param name="vertexColor">An optional vertex selection that replaces the constant per vertex.</param>
    /// <exception cref="ArgumentOutOfRangeException">A component is nonfinite or the operation is undefined.</exception>
    public SceneMaterialLayerTint(Vector4 color, SceneMaterialLayerTintOperation operation,
        SceneVertexAttributeSelection? vertexColor = null)
    {
        SceneBlendTerm.ValidateColor(color, nameof(color));
        if (!Enum.IsDefined(operation))
        {
            throw new ArgumentOutOfRangeException(nameof(operation));
        }

        Color = color;
        Operation = operation;
        VertexColor = vertexColor;
    }

    /// <summary>The constant tint, used when no vertex selection replaces it.</summary>
    public Vector4 Color { get; }

    /// <summary>How the tint combines with the sampled color.</summary>
    public SceneMaterialLayerTintOperation Operation { get; }

    /// <summary>The vertex selection that replaces <see cref="Color" />, or null.</summary>
    public SceneVertexAttributeSelection? VertexColor { get; }
}
