using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Owns one authored texture-coordinate set parallel to a primitive's vertices.</summary>
public sealed class SceneTextureCoordinates
{
    /// <summary>Copies source coordinates without changing their range, order or orientation.</summary>
    /// <param name="values">One coordinate per vertex, including coincident and unused vertices.</param>
    /// <param name="cancellationToken">Cancellation observed before allocation and every 1024 copied values.</param>
    /// <exception cref="ArgumentNullException">The source sequence is null.</exception>
    /// <exception cref="OperationCanceledException">The copy is canceled before publication.</exception>
    public SceneTextureCoordinates(IEnumerable<Vector2> values, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(values);
        cancellationToken.ThrowIfCancellationRequested();
        var copy = values.TryGetNonEnumeratedCount(out var count) ? new List<Vector2>(count) : [];
        foreach (var value in values)
        {
            if ((copy.Count & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            copy.Add(value);
        }

        cancellationToken.ThrowIfCancellationRequested();
        Values = copy.AsReadOnly();
    }

    /// <summary>Gets the immutable authored values; scene validation requires finite coordinates and the exact vertex count.</summary>
    public IReadOnlyList<Vector2> Values { get; }
}
