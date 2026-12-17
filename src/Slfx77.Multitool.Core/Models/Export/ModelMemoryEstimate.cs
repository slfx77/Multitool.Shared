namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains an explained per-model capacity estimate with the program's fixed execution reserve.</summary>
public sealed class ModelMemoryEstimate
{
    /// <summary>The minimum available capacity before admission, interpreted by the measured system-memory policy.</summary>
    public const long MinimumAvailableBytes = 4L * 1024 * 1024 * 1024;

    /// <summary>The reserve included in a model's estimated working requirement and monitored during execution.</summary>
    public const long ExecutionReserveBytes = 2L * 1024 * 1024 * 1024;

    /// <summary>Computes max(4 GiB, 8 × source bytes + companion allowance + 2 GiB) using checked arithmetic.</summary>
    /// <param name="sourceBytes">Known source size or a documented conservative estimate; never a negative unknown sentinel.</param>
    /// <param name="companionBytes">Additional decoded companion allowance in bytes.</param>
    /// <param name="evidence">A nonblank explanation of source-size and companion assumptions, at most 4096 characters.</param>
    /// <exception cref="ArgumentOutOfRangeException">A size is negative or evidence exceeds its limit.</exception>
    /// <exception cref="ArgumentException">Evidence is blank.</exception>
    /// <exception cref="OverflowException">The estimated requirement cannot be represented as a signed 64-bit byte count.</exception>
    public ModelMemoryEstimate(long sourceBytes, long companionBytes, string evidence)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(sourceBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(companionBytes);
        ArgumentException.ThrowIfNullOrWhiteSpace(evidence);
        if (evidence.Length > 4096)
        {
            throw new ArgumentOutOfRangeException(nameof(evidence));
        }

        RequiredAvailableBytes = Math.Max(MinimumAvailableBytes,
            checked(8 * sourceBytes + companionBytes + ExecutionReserveBytes));
        SourceBytes = sourceBytes;
        CompanionBytes = companionBytes;
        Evidence = evidence;
    }

    /// <summary>The known or explicitly estimated source length.</summary>
    public long SourceBytes { get; }

    /// <summary>The additional decoded companion allowance.</summary>
    public long CompanionBytes { get; }

    /// <summary>The assumptions supporting this estimate.</summary>
    public string Evidence { get; }

    /// <summary>The available bytes required before execution: physical availability or Windows current commit headroom.</summary>
    public long RequiredAvailableBytes { get; }
}
