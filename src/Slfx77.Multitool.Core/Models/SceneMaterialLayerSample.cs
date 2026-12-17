// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>A sampled texture (binding plus explicit swizzle) or a replaced constant; exactly one of the two.</summary>
/// <remarks>
///     The two factories are the only construction path, so a sample never holds both or neither form. A texture
///     sample's binding carries its UV set, transform and sampler; scalar uses read X after the swizzle (Starfield
///     reads red). A constant is converted from its declared space to linear before use: sRGB converts red, green
///     and blue with the IEC 61966-2-1 transfer function and leaves alpha, and Unknown has no defined value, which
///     the summary reports and the evaluator refuses.
/// </remarks>
public sealed record SceneMaterialLayerSample
{
    /// <summary>Retains one already validated form.</summary>
    /// <param name="binding">The texture binding, or null for a constant.</param>
    /// <param name="swizzle">The texture swizzle, or null for a constant.</param>
    /// <param name="value">The constant, or null for a texture.</param>
    /// <param name="valueSpace">The constant's declared space; Unknown for a texture.</param>
    private SceneMaterialLayerSample(SceneTextureBinding? binding, SceneTextureSwizzle? swizzle, Vector4? value,
        SceneColorSpace valueSpace)
    {
        Binding = binding;
        Swizzle = swizzle;
        Value = value;
        ValueSpace = valueSpace;
    }

    /// <summary>The sampled texture's image, sampler, coordinate set and transform, or null for a constant.</summary>
    public SceneTextureBinding? Binding { get; private init; }

    /// <summary>The channel selection applied to the sampled texture, or null for a constant.</summary>
    public SceneTextureSwizzle? Swizzle { get; }

    /// <summary>The constant in its declared space, or null for a texture.</summary>
    public Vector4? Value { get; }

    /// <summary>The constant's declared color space; Unknown for a texture sample.</summary>
    public SceneColorSpace ValueSpace { get; }

    /// <summary>Declares a sampled texture read through an explicit swizzle.</summary>
    /// <param name="binding">The image, sampler, coordinate set and optional transform.</param>
    /// <param name="swizzle">The channel selection; scalar uses read its X.</param>
    /// <returns>The texture sample.</returns>
    /// <exception cref="ArgumentNullException">The swizzle is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A binding index is negative or its transform is nonfinite.</exception>
    public static SceneMaterialLayerSample Texture(SceneTextureBinding binding, SceneTextureSwizzle swizzle)
    {
        SceneMaterialLayerStackValidation.RequireBinding(binding, nameof(binding));
        ArgumentNullException.ThrowIfNull(swizzle);
        return new SceneMaterialLayerSample(binding, swizzle, null, SceneColorSpace.Unknown);
    }

    /// <summary>Declares a replaced constant in its stated color space.</summary>
    /// <param name="value">The finite RGBA value; scalar uses read X.</param>
    /// <param name="space">The value's color space; Unknown is retained but has no evaluated value.</param>
    /// <returns>The constant sample.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A component is nonfinite or the space is undefined.</exception>
    public static SceneMaterialLayerSample Constant(Vector4 value, SceneColorSpace space)
    {
        SceneBlendTerm.ValidateColor(value, nameof(value));
        if (!Enum.IsDefined(space))
        {
            throw new ArgumentOutOfRangeException(nameof(space));
        }

        return new SceneMaterialLayerSample(null, null, value, space);
    }

    /// <summary>Copies this sample with its binding mapped; a constant is returned unchanged.</summary>
    /// <param name="map">Maps the present binding.</param>
    /// <returns>A sample keeping every other member.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The mapped binding is intrinsically invalid.</exception>
    internal SceneMaterialLayerSample MapBinding(Func<SceneTextureBinding, SceneTextureBinding> map)
    {
        if (Binding is not { } binding)
        {
            return this;
        }

        var mapped = map(binding);
        SceneMaterialLayerStackValidation.RequireBinding(mapped, nameof(map));
        return this with { Binding = mapped };
    }
}
