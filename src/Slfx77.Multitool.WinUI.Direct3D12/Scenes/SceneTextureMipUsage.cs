namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Selected color/data interpretations and their need for independently filtered lower image levels.</summary>
[Flags]
internal enum SceneTextureMipUsage
{
    /// <summary>No selected material interpretation or lower-level requirement.</summary>
    None = 0,

    /// <summary>sRGB color or emission requires mips; RGB filtering takes place in linear light.</summary>
    Color = 1,

    /// <summary>Linear data requires mips; all channels are averaged directly.</summary>
    Data = 2,

    /// <summary>The image is used as color even when its sampler has no mip filtering.</summary>
    ColorImage = 4,

    /// <summary>The image is used as linear data even when its sampler has no mip filtering.</summary>
    DataImage = 8,

    /// <summary>
    ///     A drawn material binds the image under a distance-filtering display policy: each of its roles without a
    ///     complete chain receives a display chain when the retained-pixel budget admits it.
    /// </summary>
    Display = 16
}
