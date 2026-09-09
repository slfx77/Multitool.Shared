namespace Slfx77.Multitool.Core.Media;

/// <summary>A decoded image and its position on the media timeline.</summary>
/// <param name="Image">The decoded frame. Its memory remains valid until the next read.</param>
/// <param name="Timestamp">The frame presentation time.</param>
/// <param name="Duration">The presentation duration.</param>
public sealed record VideoFrame(DecodedImage Image, TimeSpan Timestamp, TimeSpan Duration);
