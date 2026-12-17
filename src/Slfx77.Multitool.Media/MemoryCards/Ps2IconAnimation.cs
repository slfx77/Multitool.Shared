namespace Slfx77.Multitool.Media.MemoryCards;

/// <summary>How an icon moves between its shapes.</summary>
/// <param name="Length">How many frames the animation runs before it starts again.</param>
/// <param name="Speed">How many of those frames pass for each frame the console draws.</param>
/// <param name="Offset">The frame the animation starts at.</param>
/// <param name="Tracks">The weights of the shapes. The shown position is the sum of the weighted shapes.</param>
public sealed record Ps2IconAnimation(int Length, float Speed, int Offset, IReadOnlyList<Ps2IconTrack> Tracks);
