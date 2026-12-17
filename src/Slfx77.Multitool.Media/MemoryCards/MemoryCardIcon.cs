using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.MemoryCards;

/// <summary>What a console shows as a save's icon: PlayStation 2 models on their background, or PlayStation pictures.</summary>
/// <param name="Models">The PlayStation 2 icon files that can be read, the one for the list of saves first.</param>
/// <param name="Scene">The background and lights around the models, or null when the save gives none.</param>
/// <param name="Pictures">The PlayStation pictures in the order they are shown.</param>
public sealed record MemoryCardIcon(IReadOnlyList<Ps2IconFile> Models, Ps2IconScene? Scene, IReadOnlyList<DecodedImage> Pictures);
