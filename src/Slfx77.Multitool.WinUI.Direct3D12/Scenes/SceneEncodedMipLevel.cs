namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>A privately copied and admitted PNG awaiting native decoding.</summary>
/// <param name="Encoded">Owned bytes, unchanged until decoding finishes.</param>
/// <param name="Width">Admitted width.</param>
/// <param name="Height">Admitted height.</param>
/// <param name="PixelBytes">Checked RGBA8 allocation size.</param>
internal readonly record struct SceneEncodedMipLevel(byte[] Encoded, uint Width, uint Height, long PixelBytes);
