// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>The stack's coverage: one layer's opacity, weighted by an optional vertex term and windowed.</summary>
/// <remarks>
///     <para>
///         Coverage is the weight of a saturating mask whose texture term is <see cref="SourceLayer" />'s opacity value
///         (its Opacity input after any input mask; one when the layer has none), with intensity one, no detail term,
///         the optional <see cref="Vertex" /> term and <see cref="VertexShift" />, and <see cref="Remap" />; see
///         <see cref="SceneMaterialLayerMask" />. It is always clamped to [0, 1] and replaces the accumulated Opacity
///         channel. The portable alpha mode and cutoff still come from the material's render state.
///     </para>
///     <para>
///         Starfield's deferred shader does not blend opacity across layers: it reads one opacity texture through one
///         alpha blender, a = clamp(o t, 0, 1), or PositionContrast(o, t) for that mode, with t the vertex channel or
///         one (the shifted form reads one without a vertex term), and discards a below the threshold (RE-SF1,
///         verified). Its optional dither is not typed here.
///     </para>
/// </remarks>
public sealed class SceneMaterialLayerOpacity
{
    private readonly SceneMaterialLayerMaskRemap _remap = SceneMaterialLayerMaskRemap.Identity;
    private readonly SceneVertexAttributeSelection? _vertex;
    private readonly SceneMaterialLayerMaskRemap? _vertexShift;

    /// <summary>Retains an exact coverage declaration; its vertex term and windows are optional init members.</summary>
    /// <param name="sourceLayer">The layer whose opacity value is coverage.</param>
    /// <param name="rule">The engine identity of the coverage rule and its provenance.</param>
    /// <param name="sourceParameters">Optional exact source parameters, in source order.</param>
    /// <exception cref="ArgumentNullException">The rule is null.</exception>
    /// <exception cref="ArgumentException">A parameter is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The layer is outside the stack limit or there are too many parameters.</exception>
    public SceneMaterialLayerOpacity(int sourceLayer, SceneMaterialRule rule,
        IEnumerable<SceneMaterialSourceParameter>? sourceParameters = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(sourceLayer);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(sourceLayer, SceneMaterialLayerStack.MaximumLayers);
        ArgumentNullException.ThrowIfNull(rule);
        SourceLayer = sourceLayer;
        Rule = rule;
        SourceParameters = SceneMaterialLayerStackValidation.Copy(sourceParameters,
            SceneMaterialLayerBlend.MaximumSourceParameters, nameof(sourceParameters));
    }

    /// <summary>The layer whose opacity value is coverage.</summary>
    public int SourceLayer { get; }

    /// <summary>The optional vertex term: one component of a stream or of the vertex color.</summary>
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

    /// <summary>The window applied to the composed coverage; the identity by default.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A value is nonfinite or the width is not positive.</exception>
    public SceneMaterialLayerMaskRemap Remap
    {
        get => _remap;
        init
        {
            SceneMaterialLayerStackValidation.RequireRemap(value, nameof(value));
            _remap = value;
        }
    }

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

    /// <summary>The engine identity of the coverage rule and its provenance.</summary>
    public SceneMaterialRule Rule { get; }

    /// <summary>The exact source parameters, in source order.</summary>
    public IReadOnlyList<SceneMaterialSourceParameter> SourceParameters { get; }
}
