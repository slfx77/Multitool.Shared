namespace Slfx77.Multitool.Core.Tests;

/// <summary>Supplies a fixed report-planning clock and records how often it is consulted.</summary>
internal sealed class ModelReportTimeProvider : TimeProvider
{
    private readonly DateTimeOffset _now;

    /// <summary>Retains the instant returned by each clock observation.</summary>
    public ModelReportTimeProvider(DateTimeOffset now)
    {
        _now = now;
    }

    /// <summary>The number of clock observations made by report planning or publication.</summary>
    public int Reads { get; private set; }

    /// <summary>Returns the fixed instant and increments the observation count.</summary>
    public override DateTimeOffset GetUtcNow()
    {
        Reads++;
        return _now;
    }
}
