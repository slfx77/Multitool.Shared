namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains fixed-size writer fidelity counts while full rows stream into the optional run report.</summary>
public sealed class ModelFidelitySummary
{
    private readonly int[] _counts;

    /// <summary>Copies established classifications without retaining feature rows.</summary>
    /// <param name="report">The per-item writer report.</param>
    public ModelFidelitySummary(ModelFidelityReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        _counts = Enum.GetValues<ModelFidelityOutcome>().Select(report.Count).ToArray();
        Total = report.Rows.Count;
        Pending = report.PendingCount;
    }

    /// <summary>The total number of feature instances.</summary>
    public int Total { get; }

    /// <summary>The unresolved feature count, never classified as exact.</summary>
    public int Pending { get; }

    /// <summary>Gets the fixed-size count for one valid fidelity classification.</summary>
    /// <param name="outcome">The established classification.</param>
    /// <returns>The number of matching features.</returns>
    public int Count(ModelFidelityOutcome outcome)
    {
        if (!Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome));
        }

        return _counts[(int)outcome];
    }
}
