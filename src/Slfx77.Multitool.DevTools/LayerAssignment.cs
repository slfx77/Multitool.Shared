namespace Slfx77.Multitool.DevTools;

/// <summary>Assigns one analyzed source file to the layer and pattern that claimed it.</summary>
/// <param name="File">The repository-relative source file.</param>
/// <param name="Layer">The layer name.</param>
/// <param name="Partition">The pattern that claimed the file, which is also its peer-isolation identity.</param>
/// <param name="Rank">The layer's position in the declared order, counting the most general as zero.</param>
public sealed record LayerAssignment(string File, string Layer, string Partition, int Rank);
