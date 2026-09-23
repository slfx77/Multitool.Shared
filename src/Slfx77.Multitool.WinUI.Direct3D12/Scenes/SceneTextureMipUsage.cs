namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Selected material interpretations requiring independently filtered lower image levels.</summary>
[Flags]
internal enum SceneTextureMipUsage
{
    /// <summary>Selected samplers require only original level zero.</summary>
    None = 0,
    /// <summary>sRGB color or emission; RGB filtering takes place in linear light.</summary>
    Color = 1,
    /// <summary>Linear UNORM data; all channels are averaged directly.</summary>
    Data = 2
}
