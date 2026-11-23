using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains independent component selectors for a texture layer's RGBA input.</summary>
/// <remarks>
///     For example, repeating Red and repeating Alpha are distinct declarations even for a scalar mask.
///     No role-based channel choice, inversion, color conversion, or normalization is performed.
/// </remarks>
public sealed record SceneTextureSwizzle
{
    /// <summary>Creates an explicit selection for each component of the texture layer input.</summary>
    /// <param name="red">The sampled channel or constant supplying red.</param>
    /// <param name="green">The sampled channel or constant supplying green.</param>
    /// <param name="blue">The sampled channel or constant supplying blue.</param>
    /// <param name="alpha">The sampled channel or constant supplying alpha.</param>
    /// <exception cref="ArgumentOutOfRangeException">Any selector is undefined.</exception>
    public SceneTextureSwizzle(SceneTextureChannel red, SceneTextureChannel green,
        SceneTextureChannel blue, SceneTextureChannel alpha)
    {
        if (!Enum.IsDefined(red))
        {
            throw new ArgumentOutOfRangeException(nameof(red));
        }

        if (!Enum.IsDefined(green))
        {
            throw new ArgumentOutOfRangeException(nameof(green));
        }

        if (!Enum.IsDefined(blue))
        {
            throw new ArgumentOutOfRangeException(nameof(blue));
        }

        if (!Enum.IsDefined(alpha))
        {
            throw new ArgumentOutOfRangeException(nameof(alpha));
        }

        Red = red;
        Green = green;
        Blue = blue;
        Alpha = alpha;
    }

    /// <summary>The sampled channel or constant supplying red.</summary>
    public SceneTextureChannel Red { get; }

    /// <summary>The sampled channel or constant supplying green.</summary>
    public SceneTextureChannel Green { get; }

    /// <summary>The sampled channel or constant supplying blue.</summary>
    public SceneTextureChannel Blue { get; }

    /// <summary>The sampled channel or constant supplying alpha.</summary>
    public SceneTextureChannel Alpha { get; }

    /// <summary>The explicit RGBA selection that retains every input component in place.</summary>
    public static SceneTextureSwizzle Identity { get; } = new(SceneTextureChannel.Red,
        SceneTextureChannel.Green, SceneTextureChannel.Blue, SceneTextureChannel.Alpha);

    /// <summary>Selects RGBA input components without arithmetic conversion or hidden saturation.</summary>
    /// <param name="sampledTexture">Finite sampled texture components in the caller's declared numeric domain.</param>
    /// <returns>The selected components and explicit zero or one constants.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Any sampled component is nonfinite, even when unused.</exception>
    public Vector4 Evaluate(Vector4 sampledTexture)
    {
        SceneBlendTerm.ValidateColor(sampledTexture, nameof(sampledTexture));
        return new Vector4(Select(sampledTexture, Red), Select(sampledTexture, Green),
            Select(sampledTexture, Blue), Select(sampledTexture, Alpha));
    }

    /// <summary>Resolves one validated selector without changing the retained component.</summary>
    /// <param name="sampledTexture">The validated sampled RGBA components.</param>
    /// <param name="channel">The validated stored channel or constant selector.</param>
    /// <returns>The selected sample component, zero, or one.</returns>
    /// <exception cref="InvalidDataException">The selector is undefined.</exception>
    private static float Select(Vector4 sampledTexture, SceneTextureChannel channel)
    {
        return channel switch
        {
            SceneTextureChannel.Red => sampledTexture.X,
            SceneTextureChannel.Green => sampledTexture.Y,
            SceneTextureChannel.Blue => sampledTexture.Z,
            SceneTextureChannel.Alpha => sampledTexture.W,
            SceneTextureChannel.Zero => 0,
            SceneTextureChannel.One => 1,
            _ => throw new InvalidDataException("The texture channel selector is undefined.")
        };
    }
}
