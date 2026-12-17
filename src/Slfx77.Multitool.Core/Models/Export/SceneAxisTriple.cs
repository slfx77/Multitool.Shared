namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Three per-axis diagnostic values in comparison-space X, Y, Z order.</summary>
/// <param name="X">The X lane.</param>
/// <param name="Y">The Y lane.</param>
/// <param name="Z">The Z lane.</param>
public readonly record struct SceneAxisTriple(double X, double Y, double Z)
{
    /// <summary>Reads one lane by comparison-space axis index.</summary>
    /// <param name="axis">Zero through two.</param>
    public double this[int axis] => axis switch
    {
        0 => X,
        1 => Y,
        2 => Z,
        _ => throw new ArgumentOutOfRangeException(nameof(axis))
    };

    /// <summary>Copies the three lanes into a new array for serialization.</summary>
    /// <returns>X, Y and Z in order.</returns>
    public double[] ToArray()
    {
        return [X, Y, Z];
    }

    /// <summary>Copies three caller-owned lanes.</summary>
    internal static SceneAxisTriple From(ReadOnlySpan<double> lanes)
    {
        return new SceneAxisTriple(lanes[0], lanes[1], lanes[2]);
    }
}
