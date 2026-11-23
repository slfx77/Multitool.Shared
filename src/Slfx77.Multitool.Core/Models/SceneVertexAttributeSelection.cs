// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Consecutive components of the primary vertex color or of a named Vertex-domain attribute stream.</summary>
/// <remarks>
///     <para>
///         A null name selects <see cref="SceneVertex.Color" />, never the stream that
///         <see cref="ScenePrimitive.PrimaryColorAttributeIndex" /> names (select that stream by its name). A name
///         selects the one Vertex-domain stream with that exact name on each primitive using the material; scene
///         validation rejects a primitive that lacks it, has too few components or has more than one such stream.
///     </para>
///     <para>
///         Lane i of the selected value is component <see cref="FirstComponent" /> + i after the stream's declared
///         integer normalization, decoded from sRGB when <see cref="DecodeSrgb" /> is set and the component is one of
///         the stream's first three (color) components, then multiplied by <see cref="Scale" />. Lanes at or above
///         <see cref="ComponentCount" /> read as one.
///     </para>
/// </remarks>
public sealed record SceneVertexAttributeSelection
{
    /// <summary>The inclusive UTF-16 character limit for an attribute name.</summary>
    public const int MaximumAttributeNameCharacters = 256;

    /// <summary>The maximum number of consecutive components one selection reads.</summary>
    public const int MaximumSelectedComponents = 4;

    /// <summary>The component count of <see cref="SceneVertex.Color" />, selected by a null name.</summary>
    private const int VertexColorComponents = 4;

    /// <summary>The number of leading stream components that carry color and that sRGB decoding applies to.</summary>
    private const int ColorComponents = 3;

    /// <summary>Retains one exact selection without resolving it against a primitive.</summary>
    /// <param name="attributeName">The exact Vertex-domain stream name, or null for the vertex color.</param>
    /// <param name="firstComponent">The first selected component, from zero.</param>
    /// <param name="componentCount">The number of consecutive selected components, from one to four.</param>
    /// <param name="scale">A finite multiplier applied after normalization and optional sRGB decoding.</param>
    /// <exception cref="ArgumentException">The name is present but blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The name exceeds its limit, a component index or count is outside its
    ///     domain (sixteen stream components, four vertex-color components), or the scale is nonfinite.
    /// </exception>
    public SceneVertexAttributeSelection(string? attributeName, int firstComponent, int componentCount,
        float scale = 1f)
    {
        if (attributeName is not null)
        {
            if (string.IsNullOrWhiteSpace(attributeName))
            {
                throw new ArgumentException("An attribute name must be null or contain text.", nameof(attributeName));
            }

            if (attributeName.Length > MaximumAttributeNameCharacters)
            {
                throw new ArgumentOutOfRangeException(nameof(attributeName),
                    "An attribute name exceeds its character limit.");
            }
        }

        ArgumentOutOfRangeException.ThrowIfNegative(firstComponent);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(firstComponent, SceneAttributeStream.MaximumComponents);
        ArgumentOutOfRangeException.ThrowIfLessThan(componentCount, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(componentCount, MaximumSelectedComponents);
        var limit = attributeName is null ? VertexColorComponents : SceneAttributeStream.MaximumComponents;
        if (firstComponent + componentCount > limit)
        {
            throw new ArgumentOutOfRangeException(nameof(componentCount),
                "The selected components extend past the selected stream's component limit.");
        }

        if (!float.IsFinite(scale))
        {
            throw new ArgumentOutOfRangeException(nameof(scale), "A selection scale must be finite.");
        }

        AttributeName = attributeName;
        FirstComponent = firstComponent;
        ComponentCount = componentCount;
        Scale = scale;
    }

    /// <summary>The exact Vertex-domain stream name, or null for <see cref="SceneVertex.Color" />.</summary>
    public string? AttributeName { get; }

    /// <summary>The first selected component of the stream.</summary>
    public int FirstComponent { get; }

    /// <summary>The number of consecutive selected components; components not selected read as one.</summary>
    public int ComponentCount { get; }

    /// <summary>The finite multiplier applied after the stream's normalization and optional sRGB decoding.</summary>
    public float Scale { get; }

    /// <summary>
    ///     Whether selected stream components zero to two are decoded from sRGB to linear before
    ///     <see cref="Scale" />.
    /// </summary>
    /// <remarks>
    ///     The same stream may be read raw by one use and decoded by another: Starfield's shader linearizes the
    ///     vertex color it uses as a layer tint but reads the raw encoded channel it uses as a blend mask. Shared
    ///     applies the IEC 61966-2-1 transfer function exactly; a per-game evaluator may reproduce an engine's
    ///     approximation of it.
    /// </remarks>
    public bool DecodeSrgb { get; init; }

    /// <summary>Reads one lane of an interpolated selection as Shared's evaluators define it.</summary>
    /// <param name="value">The selected components in lanes zero onward, after the stream's normalization.</param>
    /// <param name="lane">The lane, from zero to three.</param>
    /// <returns>The decoded and scaled component, or one for a lane beyond the selection.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The lane is outside zero to three.</exception>
    internal double Lane(Vector4 value, int lane)
    {
        if (lane >= ComponentCount)
        {
            return 1;
        }

        var component = SceneBlendTerm.GetComponent(value, lane);
        if (DecodeSrgb && FirstComponent + lane < ColorComponents)
        {
            component = SceneMaterialLayerStackEvaluator.SrgbToLinear(component);
        }

        return component * Scale;
    }
}
