// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>The weight of a blend or an input mask: a mask product or a vertex-shifted mask, then a window.</summary>
/// <remarks>
///     <para>
///         Let T, V and D be the X of <see cref="Texture" />, lane 0 of <see cref="Vertex" /> and the X of
///         <see cref="Detail" />, each one when absent. Without <see cref="VertexShift" /> the mask is the product
///         m = T V D <see cref="Intensity" />. With it, the vertex term shifts the mask instead of scaling it:
///         t = V D, a = clamp((t - S.Low) / S.Width, 0, 1) and m = clamp(T Intensity + 2 a - 1, 0, 1), with S the vertex
///         shift. The weight is w = (m - <see cref="Remap" />.Low) / Remap.Width, clamped to [0, 1] only when
///         <see cref="Saturate" /> is set; operators that saturate their own weight say so.
///     </para>
///     <para>
///         Starfield (RE-SF1, verified 2026-10-13): T is the blender mask's red (an absent mask texture reads zero in the
///         shader, which a reader declares as a constant texture term), the intensity multiplies it, V is the raw vertex
///         channel, and D is the detail mask's red or, with the vertex term, its channel matching the vertex channel.
///         Every operator but PositionContrast weighs by the unsaturated product. PositionContrast with its vertex term is
///         the shifted form with S = (lo, r), Remap = (lo2, r2) and Saturate; without it the shader reads t = 0.5, which
///         folds into the product form with Remap = (lo2 - s, r2), s = 2 a(0.5) - 1, and Saturate. The ColorEmissive
///         factor 1 + (T - 1) I is an input mask with intensity I and Remap = (I - 1, 1), unsaturated; an absent mask
///         texture then gives the factor one, as the shader does.
///     </para>
/// </remarks>
public sealed class SceneMaterialLayerMask
{
    private readonly IReadOnlyList<SceneMaterialSourceParameter> _sourceParameters =
        Array.Empty<SceneMaterialSourceParameter>();

    private readonly SceneVertexAttributeSelection? _vertex;
    private readonly SceneMaterialLayerMaskRemap? _vertexShift;

    /// <summary>Retains a mask's exact intensity and window; its terms are optional init members.</summary>
    /// <param name="intensity">The finite multiplier of the texture term.</param>
    /// <param name="remap">The window applied to the composed mask; its width must be positive.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The intensity or a window value is nonfinite, or the width is not
    ///     positive.
    /// </exception>
    public SceneMaterialLayerMask(float intensity, SceneMaterialLayerMaskRemap remap)
    {
        SceneMaterialLayerStackValidation.RequireFinite(intensity, nameof(intensity));
        SceneMaterialLayerStackValidation.RequireRemap(remap, nameof(remap));
        Intensity = intensity;
        Remap = remap;
    }

    /// <summary>The mask term T, read through X after swizzle; a texture or a constant (a replaced mask).</summary>
    public SceneMaterialLayerSample? Texture { get; init; }

    /// <summary>The vertex term V: one component of a stream or of the vertex color.</summary>
    /// <exception cref="ArgumentException">The selection reads more than one component.</exception>
    public SceneVertexAttributeSelection? Vertex
    {
        get => _vertex;
        init
        {
            SceneMaterialLayerStackValidation.RequireSingleComponent(value, nameof(value));
            _vertex = value;
        }
    }

    /// <summary>The detail term D, read through X after swizzle; it multiplies the vertex term in the shifted form.</summary>
    public SceneMaterialLayerSample? Detail { get; init; }

    /// <summary>The finite multiplier of the texture term.</summary>
    public float Intensity { get; }

    /// <summary>The window applied to the composed mask.</summary>
    public SceneMaterialLayerMaskRemap Remap { get; }

    /// <summary>The window of the vertex term in the shifted form, or null for the product form.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A value is nonfinite or the width is not positive.</exception>
    public SceneMaterialLayerMaskRemap? VertexShift
    {
        get => _vertexShift;
        init
        {
            if (value is { } window)
            {
                SceneMaterialLayerStackValidation.RequireRemap(window, nameof(value));
            }

            _vertexShift = value;
        }
    }

    /// <summary>Whether the windowed weight is clamped to [0, 1]; false leaves it as the window maps it.</summary>
    public bool Saturate { get; init; }

    /// <summary>
    ///     The engine identity of this mask when no enclosing blend states it, as for an input mask such as Starfield's
    ///     ColorEmissive mask source; null when the enclosing declaration's rule covers it.
    /// </summary>
    public SceneMaterialRule? Rule { get; init; }

    /// <summary>The exact source parameters of an input mask's engine identity, in source order.</summary>
    /// <exception cref="ArgumentException">An entry is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">There are more than the blend parameter limit.</exception>
    public IReadOnlyList<SceneMaterialSourceParameter> SourceParameters
    {
        get => _sourceParameters;
        init => _sourceParameters = SceneMaterialLayerStackValidation.Copy(value,
            SceneMaterialLayerBlend.MaximumSourceParameters, nameof(value));
    }

    /// <summary>Copies this mask with every sampled binding mapped and every other member kept.</summary>
    /// <param name="map">Maps one present binding.</param>
    /// <returns>The mapped mask.</returns>
    internal SceneMaterialLayerMask MapBindings(Func<SceneTextureBinding, SceneTextureBinding> map)
    {
        return new SceneMaterialLayerMask(Intensity, Remap)
        {
            Texture = Texture?.MapBinding(map),
            Vertex = Vertex,
            Detail = Detail?.MapBinding(map),
            VertexShift = VertexShift,
            Saturate = Saturate,
            Rule = Rule,
            SourceParameters = SourceParameters
        };
    }
}
