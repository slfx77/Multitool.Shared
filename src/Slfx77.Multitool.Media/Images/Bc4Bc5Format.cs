namespace Slfx77.Multitool.Media.Images;

/// <summary>Selects an explicit unsigned normalized BC4 or BC5 channel layout.</summary>
public enum Bc4Bc5Format
{
    /// <summary>Eight-byte BC4 blocks store one unsigned normalized red channel.</summary>
    Bc4Unorm,

    /// <summary>Sixteen-byte BC5 blocks store unsigned normalized red and green channels, in that order.</summary>
    Bc5Unorm
}
