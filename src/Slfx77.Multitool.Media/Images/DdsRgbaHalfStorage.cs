namespace Slfx77.Multitool.Media.Images;

/// <summary>Explicit source format interpretations accepted by the borrowed RGBA binary16 surface reader.</summary>
public enum DdsRgbaHalfStorage
{
    /// <summary>A DDS DX10 extension explicitly declares DXGI_FORMAT_R16G16B16A16_FLOAT (10).</summary>
    DxgiR16G16B16A16Float = 10,

    /// <summary>The caller's source provenance establishes numeric FourCC 113 as D3D9 A16B16G16R16F, not DXGI 113.</summary>
    LegacyD3D9A16B16G16R16F = 113
}
