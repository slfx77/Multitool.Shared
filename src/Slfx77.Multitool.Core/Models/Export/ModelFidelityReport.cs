namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Owns bounded, uniquely identified feature rows for one writer's plan or completed output.</summary>
public sealed class ModelFidelityReport
{
    /// <summary>The maximum number of feature-instance rows accepted from a writer.</summary>
    public const int MaximumRows = 65536;

    private readonly int[] _counts = new int[6];

    /// <summary>Copies rows in writer order, rejecting duplicate element/feature identities.</summary>
    /// <param name="rows">A possibly lazy row producer.</param>
    /// <param name="cancellationToken">Cancels copying without retaining the producer.</param>
    /// <exception cref="ArgumentException">Rows are null, duplicated, or exceed count or 32 Mi-character text limits.</exception>
    /// <exception cref="OperationCanceledException">Copying is canceled.</exception>
    public ModelFidelityReport(IEnumerable<ModelFidelityRow> rows, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var copy = new List<ModelFidelityRow>();
        var identities = new HashSet<(SceneElementRef, string)>();
        long characters = 0;
        cancellationToken.ThrowIfCancellationRequested();
        foreach (var row in rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (row is null || copy.Count == MaximumRows || !identities.Add((row.Target, row.FeatureId)))
            {
                throw new ArgumentException(
                    "Fidelity rows must be bounded, non-null and unique by element and feature.", nameof(rows));
            }

            characters += (long)row.FeatureId.Length + row.ReasonCode.Length + row.Description.Length +
                          (row.Bounds?.Domain.Length ?? 0) + (row.Bounds?.Unit.Length ?? 0);
            if (characters > 32L * 1024 * 1024)
            {
                throw new ArgumentException("The fidelity report exceeds its text budget.", nameof(rows));
            }

            if (row.Outcome is { } outcome)
            {
                _counts[(int)outcome]++;
            }
            else
            {
                PendingCount++;
            }

            copy.Add(row);
        }

        cancellationToken.ThrowIfCancellationRequested();
        Rows = copy.AsReadOnly();
    }

    /// <summary>The owned, ordered rows. Display names do not participate in identity.</summary>
    public IReadOnlyList<ModelFidelityRow> Rows { get; }

    /// <summary>The number of feature instances whose fidelity has not yet been established.</summary>
    public int PendingCount { get; }

    /// <summary>Returns a constant-time total for one completed classification.</summary>
    /// <param name="outcome">The requested established classification.</param>
    /// <returns>The number of matching rows, excluding pending work.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The classification is undefined.</exception>
    public int Count(ModelFidelityOutcome outcome)
    {
        if (!Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome));
        }

        return _counts[(int)outcome];
    }
}
