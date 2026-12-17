namespace Slfx77.Multitool.Media.MemoryCards;

/// <summary>How strongly one shape of an icon counts at one moment.</summary>
/// <param name="Time">The moment, in the frames of the icon's animation.</param>
/// <param name="Weight">The share of the shape, from 0 to 1. Between two moments it changes evenly.</param>
public readonly record struct Ps2IconKeyFrame(float Time, float Weight);
