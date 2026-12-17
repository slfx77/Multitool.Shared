namespace Slfx77.Multitool.Media.Models;

/// <summary>The admitted source-color contribution to the RGB blend equation.</summary>
internal enum ModelGltfBlendSourceTerm
{
    /// <summary>No source emission.</summary>
    Zero,

    /// <summary>The source RGB.</summary>
    Color,

    /// <summary>The source RGB multiplied componentwise by itself.</summary>
    ColorSquared,

    /// <summary>The source RGB multiplied by source alpha.</summary>
    ColorTimesAlpha
}
