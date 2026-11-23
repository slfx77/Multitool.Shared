namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Reports work within a writer phase using invariant phase identity and explicit units.</summary>
public sealed record ModelWriteProgress
{
    /// <summary>Records a nonnegative cumulative amount without manufacturing an unknown total.</summary>
    /// <param name="phase">The invariant phase, such as decode, lower, stage or commit.</param>
    /// <param name="unit">The counted unit, such as bytes, images or primitives.</param>
    /// <param name="completed">Completed work in that unit.</param>
    /// <param name="total">The total if known, at least completed.</param>
    /// <exception cref="ArgumentException">The phase/unit is blank or counts are inconsistent.</exception>
    public ModelWriteProgress(string phase, string unit, long completed, long? total = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(phase);
        ArgumentException.ThrowIfNullOrWhiteSpace(unit);
        if (completed < 0 || total < completed)
        {
            throw new ArgumentOutOfRangeException(nameof(completed));
        }

        Phase = phase;
        Unit = unit;
        Completed = completed;
        Total = total;
    }

    /// <summary>The invariant processing phase.</summary>
    public string Phase { get; }

    /// <summary>The unit shared by both counts.</summary>
    public string Unit { get; }

    /// <summary>The cumulative completed count.</summary>
    public long Completed { get; }

    /// <summary>The known total, or null.</summary>
    public long? Total { get; }
}
