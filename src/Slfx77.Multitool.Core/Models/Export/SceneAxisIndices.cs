namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Three per-axis diagnostic selections in comparison-space X, Y, Z order.</summary>
/// <param name="X">The X lane.</param>
/// <param name="Y">The Y lane.</param>
/// <param name="Z">The Z lane.</param>
public readonly record struct SceneAxisIndices(int X, int Y, int Z)
{
    /// <summary>Reads one lane by comparison-space axis index.</summary>
    /// <param name="axis">Zero through two.</param>
    public int this[int axis] => axis switch
    {
        0 => X,
        1 => Y,
        2 => Z,
        _ => throw new ArgumentOutOfRangeException(nameof(axis))
    };

    /// <summary>Copies the three lanes into a new array for serialization.</summary>
    /// <returns>X, Y and Z in order.</returns>
    public int[] ToArray()
    {
        return [X, Y, Z];
    }

    /// <summary>Copies three caller-owned lanes.</summary>
    internal static SceneAxisIndices From(ReadOnlySpan<int> lanes)
    {
        return new SceneAxisIndices(lanes[0], lanes[1], lanes[2]);
    }
}
