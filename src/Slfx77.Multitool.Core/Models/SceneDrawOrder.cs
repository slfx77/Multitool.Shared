namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains explicit draw priority and the source's requested depth sorting.</summary>
public sealed class SceneDrawOrder
{
    /// <summary>Records ordering without rewriting document traversal or inferring transparency.</summary>
    /// <param name="priority">The relative draw priority; lower values precede higher values.</param>
    /// <param name="sort">Ordering within equal priority, with authored order breaking depth ties.</param>
    /// <exception cref="ArgumentOutOfRangeException">The sorting rule is undefined.</exception>
    public SceneDrawOrder(int priority, SceneDrawSort sort = SceneDrawSort.Authored)
    {
        if (!Enum.IsDefined(sort))
        {
            throw new ArgumentOutOfRangeException(nameof(sort));
        }

        Priority = priority;
        Sort = sort;
    }

    /// <summary>The source draw priority, including negative priorities.</summary>
    public int Priority { get; }

    /// <summary>The explicit ordering within that priority.</summary>
    public SceneDrawSort Sort { get; }
}
