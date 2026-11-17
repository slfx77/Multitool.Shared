using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Pixels and immutable preparation/admission facts returned by one successfully retired capture attempt.</summary>
/// <param name="Image">The caller-owned straight-alpha RGBA8 image, with the existing capture ownership contract.</param>
/// <param name="DisplayFiltering">The exact attempt's display policy and image/resource admission facts.</param>
/// <remarks>No native resource or source lifetime is retained. A queued capture cannot replace these facts.</remarks>
public sealed record NativeSceneCaptureResult(DecodedImage Image, NativeSceneDisplayFilteringReport DisplayFiltering)
{
    /// <summary>Gets the verified stock display-blend policy digest for this completed capture, or null.</summary>
    /// <remarks>Receipt writers can retain this optional native rendering identity alongside their source identity.</remarks>
    public string? DisplayBlendsDigest { get; init; }
}
