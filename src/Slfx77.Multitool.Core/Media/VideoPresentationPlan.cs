namespace Slfx77.Multitool.Core.Media;

/// <summary>
///     One presentation decision for a decoded video: the whole scale the bridge applies to each frame, whether the
///     result is pixel-perfect, the presenter box in device-independent pixels when one is needed, and the bytes the
///     bridge may retain.
/// </summary>
/// <param name="Scale">The positive whole enlargement the bridge applies to each decoded frame.</param>
/// <param name="PixelPerfect">True when every stored pixel covers exactly Scale by Scale device pixels.</param>
/// <param name="PresenterWidthDips">
///     The presenter box width, or null when the presenter fills its host and the compositor
///     resamples.
/// </param>
/// <param name="PresenterHeightDips">
///     The presenter box height, or null when the presenter fills its host and the
///     compositor resamples.
/// </param>
/// <param name="MaximumBufferedBytes">
///     The bytes the bridge may retain: the sample count times the stored-plus-scaled
///     sample size, with no slack.
/// </param>
public sealed record VideoPresentationPlan(
    int Scale,
    bool PixelPerfect,
    double? PresenterWidthDips,
    double? PresenterHeightDips,
    long MaximumBufferedBytes);
