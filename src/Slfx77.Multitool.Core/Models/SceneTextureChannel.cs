namespace Slfx77.Multitool.Core.Models;

/// <summary>Selects one stored texture component or an explicit constant for a layer input.</summary>
/// <remarks>These selectors do not imply color-space conversion, normal reconstruction, or signed normalization.</remarks>
public enum SceneTextureChannel
{
    /// <summary>The texture's red component.</summary>
    Red,

    /// <summary>The texture's green component.</summary>
    Green,

    /// <summary>The texture's blue component.</summary>
    Blue,

    /// <summary>The texture's alpha component.</summary>
    Alpha,

    /// <summary>The exact numeric value zero.</summary>
    Zero,

    /// <summary>The exact numeric value one.</summary>
    One
}
