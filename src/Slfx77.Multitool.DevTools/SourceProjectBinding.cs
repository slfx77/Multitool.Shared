namespace Slfx77.Multitool.DevTools;

/// <summary>Connects an evaluated reference to one selected current source framework.</summary>
/// <param name="ProjectId">Exact target project/framework graph identity.</param>
/// <param name="Aliases">The evaluated aliases for this direct source reference.</param>
internal sealed record SourceProjectBinding(string ProjectId, string[] Aliases);
