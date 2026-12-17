namespace Slfx77.Multitool.Core.Caching;

/// <summary>A per-application thumbnail cache limit the user sets: Off, or 16 MiB steps up to 16 GiB.</summary>
/// <remarks>
///     Units are binary: one step is 16,777,216 bytes. The default, 512 MiB, is the limit every earlier build records,
///     so a folder left at the default still opens in those builds. The entry bound scales with the limit at the
///     default's ratio of one entry per 32 KiB (16 MiB: 512, 512 MiB: 16,384, 16 GiB: 524,288).
/// </remarks>
public readonly record struct ThumbnailCacheLimit
{
    /// <summary>One slider step in bytes.</summary>
    public const long StepBytes = 16L * 1024 * 1024;

    /// <summary>The highest limit in bytes.</summary>
    public const long MaximumBytes = 16L * 1024 * 1024 * 1024;

    /// <summary>The number of steps from Off to the highest limit.</summary>
    public const int MaximumSteps = (int)(MaximumBytes / StepBytes);

    private const long BytesPerEntry = 32L * 1024;

    /// <summary>Creates a limit from a validated step count.</summary>
    /// <param name="steps">0 (Off) to <see cref="MaximumSteps" />.</param>
    private ThumbnailCacheLimit(int steps)
    {
        Steps = steps;
    }

    /// <summary>The default limit, 512 MiB, equal to <see cref="ThumbnailDiskCache.DefaultMaximumBytes" />.</summary>
    public static ThumbnailCacheLimit Default { get; } = new((int)(ThumbnailDiskCache.DefaultMaximumBytes / StepBytes));

    /// <summary>The cache turned off: nothing is read or written and saved thumbnails are removed.</summary>
    public static ThumbnailCacheLimit Off { get; } = new(0);

    /// <summary>The number of 16 MiB steps; zero is Off.</summary>
    public int Steps { get; }

    /// <summary>The limit in bytes; zero is Off.</summary>
    public long Bytes => Steps * StepBytes;

    /// <summary>Whether the cache is turned off.</summary>
    public bool IsOff => Steps == 0;

    /// <summary>The entry bound recorded with this limit; zero when Off.</summary>
    public int EntryBound => IsOff ? 0 : (int)Math.Max(16, Bytes / BytesPerEntry);

    /// <summary>Creates a limit from a step count.</summary>
    /// <param name="steps">0 (Off) to <see cref="MaximumSteps" />.</param>
    /// <returns>The limit.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The step count is outside 0 to 1,024.</exception>
    public static ThumbnailCacheLimit FromSteps(int steps)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(steps);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(steps, MaximumSteps);
        return new ThumbnailCacheLimit(steps);
    }

    /// <summary>Creates a limit from a byte count on the 16 MiB grid.</summary>
    /// <param name="bytes">0 (Off) to 16 GiB, a multiple of 16 MiB.</param>
    /// <returns>The limit.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The byte count is negative, too large or off the grid.</exception>
    public static ThumbnailCacheLimit FromBytes(long bytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bytes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(bytes, MaximumBytes);
        if (bytes % StepBytes != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(bytes), bytes,
                "A thumbnail cache limit is a multiple of 16 MiB.");
        }

        return new ThumbnailCacheLimit((int)(bytes / StepBytes));
    }

    /// <summary>The nearest step for a recorded byte count, which explicit callers may have written off the grid.</summary>
    /// <param name="bytes">A recorded byte count; negative values are treated as Off.</param>
    /// <returns>The nearest limit between Off and 16 GiB; any recorded nonzero limit maps to at least one step.</returns>
    public static ThumbnailCacheLimit Nearest(long bytes)
    {
        if (bytes <= 0)
        {
            return Off;
        }

        if (bytes >= MaximumBytes)
        {
            return new ThumbnailCacheLimit(MaximumSteps);
        }

        return new ThumbnailCacheLimit((int)Math.Max(1, (bytes + StepBytes / 2) / StepBytes));
    }
}
