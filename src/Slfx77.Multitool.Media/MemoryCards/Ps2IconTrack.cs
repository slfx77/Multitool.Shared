namespace Slfx77.Multitool.Media.MemoryCards;

/// <summary>The weights of one shape over an icon's animation.</summary>
/// <param name="Shape">
///     The shape's number as the file gives it. An icon with a single shape often names a shape it does not have; it then
///     stands still.
/// </param>
/// <param name="Keys">The weights, in time order.</param>
public sealed record Ps2IconTrack(int Shape, IReadOnlyList<Ps2IconKeyFrame> Keys);
