namespace Slfx77.Multitool.Media.MemoryCards;

/// <summary>One icon file of a PlayStation 2 save.</summary>
/// <param name="Name">The file's name.</param>
/// <param name="Uses">When the console shows it.</param>
/// <param name="Model">The icon.</param>
public sealed record Ps2IconFile(string Name, Ps2IconUses Uses, Ps2IconModel Model);
