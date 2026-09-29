namespace Slfx77.Multitool.Core.Models;

/// <summary>Records the source interpretation of alpha independently of channel count and material blending.</summary>
public enum SceneAlphaMeaning
{
    /// <summary>The reader has not established alpha's meaning.</summary>
    Unknown = 0,

    /// <summary>The texture is declared opaque.</summary>
    Opaque = 1,

    /// <summary>Alpha is opacity and color samples are not multiplied by it.</summary>
    Straight = 2,

    /// <summary>Alpha is opacity and color samples are already multiplied by it.</summary>
    Premultiplied = 3,

    /// <summary>Alpha expresses coverage under source-specific rendering rules.</summary>
    Coverage = 4,

    /// <summary>The channel stores auxiliary data, such as a material parameter, rather than opacity.</summary>
    Auxiliary = 5
}
