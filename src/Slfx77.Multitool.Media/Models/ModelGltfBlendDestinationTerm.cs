namespace Slfx77.Multitool.Media.Models;

/// <summary>The admitted multiplier applied to background RGB by transmission.</summary>
internal enum ModelGltfBlendDestinationTerm
{
    /// <summary>No transmitted background.</summary>
    Zero,

    /// <summary>The unchanged background.</summary>
    One,

    /// <summary>The background multiplied by source RGB.</summary>
    Color,

    /// <summary>The background multiplied by one minus source alpha.</summary>
    OneMinusAlpha
}
