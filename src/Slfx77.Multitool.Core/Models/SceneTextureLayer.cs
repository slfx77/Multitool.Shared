using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains one ordered source texture contribution and its explicit RGBA combination equations.</summary>
/// <remarks>
///     The swizzled sample is multiplied componentwise by Constant before it supplies the equations'
///     source input; the accumulated previous value supplies their destination input. RGB comes from ColorOp
///     and alpha from AlphaOp. ResultScale is applied afterward, followed only by the optional ClampResult.
///     Equation clamps remain independent and occur before ResultScale. Roles do not change this algebra.
///     Evaluation uses double intermediates and rounds only the final RGBA output to single precision; it does
///     not establish GPU quantization, filtering, color-space, lighting, or game-specific shader equivalence.
/// </remarks>
public sealed record SceneTextureLayer
{
    /// <summary>Creates a source layer without deriving equations, channels, or clamps from its role.</summary>
    /// <param name="role">The layer's declared source purpose.</param>
    /// <param name="binding">The exact image, sampler, coordinate domain, and optional coordinate transform.</param>
    /// <param name="swizzle">The explicit selection of channels and constants from the sampled texture.</param>
    /// <param name="colorOp">The equation supplying RGB from the transformed sample and previous accumulation.</param>
    /// <param name="alphaOp">The independent equation supplying alpha from the same inputs.</param>
    /// <param name="resultScale">Finite signed or HDR component multipliers applied after the equations.</param>
    /// <param name="constant">Finite signed or HDR component multipliers applied after swizzle and before the equations.</param>
    /// <param name="clampResult">Whether to clamp the final scaled RGBA result to [0, 1].</param>
    /// <exception cref="ArgumentNullException">The swizzle or either equation is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The role is undefined, a binding index is negative,
    ///     or a numeric parameter is nonfinite.
    /// </exception>
    /// <remarks>Document image/sampler bounds and primitive coordinate availability are checked by scene validation.</remarks>
    public SceneTextureLayer(SceneTextureLayerRole role, SceneTextureBinding binding,
        SceneTextureSwizzle swizzle, SceneBlendEquation colorOp, SceneBlendEquation alphaOp,
        Vector4 resultScale, Vector4 constant, bool clampResult = false)
    {
        if (!Enum.IsDefined(role)) throw new ArgumentOutOfRangeException(nameof(role));
        ValidateBinding(binding);
        ArgumentNullException.ThrowIfNull(swizzle);
        ArgumentNullException.ThrowIfNull(colorOp);
        ArgumentNullException.ThrowIfNull(alphaOp);
        SceneBlendTerm.ValidateColor(resultScale, nameof(resultScale));
        SceneBlendTerm.ValidateColor(constant, nameof(constant));
        Role = role;
        Binding = binding;
        Swizzle = swizzle;
        ColorOp = colorOp;
        AlphaOp = alphaOp;
        ResultScale = resultScale;
        Constant = constant;
        ClampResult = clampResult;
    }

    /// <summary>The source purpose, which does not imply a combiner or renderer capability.</summary>
    public SceneTextureLayerRole Role { get; }

    /// <summary>The exact image, sampler, UV domain, and optional transform for this occurrence.</summary>
    public SceneTextureBinding Binding { get; }

    /// <summary>The channel selection applied before Constant multiplies the sample.</summary>
    public SceneTextureSwizzle Swizzle { get; }

    /// <summary>The equation supplying RGB; its alpha output is unused.</summary>
    public SceneBlendEquation ColorOp { get; }

    /// <summary>The equation supplying alpha; its RGB outputs are unused.</summary>
    public SceneBlendEquation AlphaOp { get; }

    /// <summary>The component multipliers applied after both equations and their optional clamps.</summary>
    public Vector4 ResultScale { get; }

    /// <summary>The component multipliers applied after swizzle and before either equation.</summary>
    public Vector4 Constant { get; }

    /// <summary>Whether the scaled result is clamped to [0, 1] after applying ResultScale.</summary>
    public bool ClampResult { get; }

    /// <summary>Combines one sampled texture value with the previously accumulated RGBA value.</summary>
    /// <param name="sampledTexture">Finite sampled RGBA before swizzle, in the declared combination domain.</param>
    /// <param name="accumulated">The finite previous RGBA result in the same numeric domain.</param>
    /// <returns>The analytically combined RGBA value rounded to single precision after all declared steps.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Any input component is nonfinite.</exception>
    /// <exception cref="InvalidDataException">An output is nonfinite or rounds to a nonfinite single.</exception>
    public Vector4 Evaluate(Vector4 sampledTexture, Vector4 accumulated)
    {
        var swizzled = Swizzle.Evaluate(sampledTexture);
        SceneBlendTerm.ValidateColor(accumulated, nameof(accumulated));
        ReadOnlySpan<double> source =
        [
            (double)swizzled.X * Constant.X, (double)swizzled.Y * Constant.Y,
            (double)swizzled.Z * Constant.Z, (double)swizzled.W * Constant.W
        ];
        ReadOnlySpan<double> destination = [accumulated.X, accumulated.Y, accumulated.Z, accumulated.W];
        return new Vector4(EvaluateComponent(source, destination, 0),
            EvaluateComponent(source, destination, 1), EvaluateComponent(source, destination, 2),
            EvaluateComponent(source, destination, 3));
    }

    /// <summary>Applies the selected equation, output scale, and optional final clamp to one component.</summary>
    /// <param name="source">The swizzled sample multiplied by the layer constant, stored as four finite doubles.</param>
    /// <param name="destination">The previous accumulation, stored as four finite doubles.</param>
    /// <param name="component">The zero-based RGBA output index.</param>
    /// <returns>The final finite single-precision component.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The component index is invalid.</exception>
    /// <exception cref="InvalidDataException">The result is nonfinite or cannot be represented as a finite single.</exception>
    private float EvaluateComponent(ReadOnlySpan<double> source, ReadOnlySpan<double> destination, int component)
    {
        var equation = component == 3 ? AlphaOp : ColorOp;
        var result = equation.EvaluateComponent(source, destination, component) *
                     SceneBlendTerm.GetComponent(ResultScale, component);
        if (!double.IsFinite(result)) throw new InvalidDataException("The texture layer produced a nonfinite result.");
        return SceneBlendTerm.ToSingle(ClampResult ? Math.Clamp(result, 0, 1) : result);
    }

    /// <summary>Rejects intrinsically invalid bindings without consulting a document or normalizing UV transforms.</summary>
    /// <param name="binding">The image, sampler, coordinate selection, and transform to retain.</param>
    /// <exception cref="ArgumentOutOfRangeException">A binding index is negative or a transform parameter is nonfinite.</exception>
    private static void ValidateBinding(SceneTextureBinding binding)
    {
        if (binding.ImageIndex < 0 || binding.SamplerIndex < 0 || binding.TextureCoordinateSet < 0)
            throw new ArgumentOutOfRangeException(nameof(binding), "Texture binding indices must be nonnegative.");
        if (binding.Transform is not { } transform) return;
        if (!float.IsFinite(transform.Offset.X) || !float.IsFinite(transform.Offset.Y) ||
            !float.IsFinite(transform.Scale.X) || !float.IsFinite(transform.Scale.Y) ||
            !float.IsFinite(transform.Rotation) || transform.TextureCoordinateOverride is < 0)
            throw new ArgumentOutOfRangeException(nameof(binding),
                "Texture transforms require finite parameters and a nonnegative coordinate override.");
    }
}
