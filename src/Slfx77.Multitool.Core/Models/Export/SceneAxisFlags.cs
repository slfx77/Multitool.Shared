namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Three per-axis diagnostic flags in comparison-space X, Y, Z order.</summary>
/// <param name="X">The X lane.</param>
/// <param name="Y">The Y lane.</param>
/// <param name="Z">The Z lane.</param>
public readonly record struct SceneAxisFlags(bool X, bool Y, bool Z)
{
    /// <summary>Reads one lane by comparison-space axis index.</summary>
    /// <param name="axis">Zero through two.</param>
    public bool this[int axis] => axis switch
    {
        0 => X,
        1 => Y,
        2 => Z,
        _ => throw new ArgumentOutOfRangeException(nameof(axis))
    };

    /// <summary>Whether any lane is set.</summary>
    public bool Any => X || Y || Z;

    /// <summary>Copies the three lanes into a new array for serialization.</summary>
    /// <returns>X, Y and Z in order.</returns>
    public bool[] ToArray()
    {
        return [X, Y, Z];
    }
}
