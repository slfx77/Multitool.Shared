namespace Slfx77.Multitool.Core.Models;

/// <summary>Identifies source channel organization without deriving color space or alpha behavior.</summary>
public enum SceneTextureChannels
{
    /// <summary>The reader has not established the channel organization.</summary>
    Unknown = 0,

    /// <summary>A single red or source-defined scalar channel.</summary>
    R = 1,

    /// <summary>Red and green channels without a synthesized third channel.</summary>
    Rg = 2,

    /// <summary>Red, green and blue channels.</summary>
    Rgb = 3,

    /// <summary>Red, green, blue and a fourth channel whose meaning is declared separately.</summary>
    Rgba = 4,

    /// <summary>A luminance channel without an implied color-space conversion.</summary>
    Luminance = 5,

    /// <summary>Luminance and a separate alpha or auxiliary channel.</summary>
    LuminanceAlpha = 6,

    /// <summary>Palette indices whose interpretation remains source-specific.</summary>
    Indexed = 7
}
