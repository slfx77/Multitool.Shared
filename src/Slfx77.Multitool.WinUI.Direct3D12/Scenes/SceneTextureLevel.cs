using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>One privately prepared upload level, either original RGBA8 or interpreted linear RGBA float32.</summary>
/// <remarks>
///     The containing scene owns the borrowed pixel memory. Float levels already contain the
///     selected color/data interpretation and must never receive an additional sRGB shader view.
/// </remarks>
internal sealed class SceneTextureLevel
{
    /// <summary>Borrows an ordinary straight-alpha RGBA8 level without copying its pixels.</summary>
    /// <param name="image">The immutable source level; color/data interpretation belongs to its shader view.</param>
    internal SceneTextureLevel(DecodedImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        Width = image.Width;
        Height = image.Height;
        Pixels = image.Pixels;
    }

    /// <summary>Borrows a straight-alpha float32 level with its color/data interpretation already applied.</summary>
    /// <param name="image">The immutable linear-channel level with little-endian float32 components.</param>
    internal SceneTextureLevel(LinearRgbaImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        Width = image.Width;
        Height = image.Height;
        Pixels = image.Pixels;
        IsLinearFloat = true;
    }

    /// <summary>Gets the original level width.</summary>
    internal int Width { get; }

    /// <summary>Gets the original level height.</summary>
    internal int Height { get; }

    /// <summary>Gets the retained tightly packed upload bytes.</summary>
    internal ReadOnlyMemory<byte> Pixels { get; }

    /// <summary>Gets whether the components are already interpreted linear float32 rather than RGBA8.</summary>
    internal bool IsLinearFloat { get; }

    /// <summary>Gets the actual upload stride for one pixel.</summary>
    internal int BytesPerPixel => IsLinearFloat ? 16 : 4;
}
