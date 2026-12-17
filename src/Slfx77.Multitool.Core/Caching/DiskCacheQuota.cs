namespace Slfx77.Multitool.Core.Caching;

/// <summary>One recorded cache limit: total logical bytes and entries, or the recorded Off state.</summary>
/// <param name="Bytes">Logical file-byte budget including the 1 KiB metadata reserve, or zero when Off.</param>
/// <param name="Entries">Total entry bound across all shards, or zero when Off.</param>
internal sealed record DiskCacheQuota(long Bytes, int Entries)
{
    /// <summary>The fixed shard count every recorded configuration declares.</summary>
    public const int ShardCount = 16;

    /// <summary>Bytes reserved from the budget for leases, state markers and the configuration record.</summary>
    public const int MetadataReserve = 1024;

    /// <summary>The recorded Off state: nothing is read or written.</summary>
    public static DiskCacheQuota Off { get; } = new(0, 0);

    /// <summary>Whether the record says the cache is turned off.</summary>
    public bool IsOff => Bytes == 0 && Entries == 0;

    /// <summary>Each shard's equal, rounded-down share of the byte budget.</summary>
    public long ShardBytes => IsOff ? 0 : (Bytes - MetadataReserve) / ShardCount;

    /// <summary>Each shard's equal, rounded-down share of the entry bound.</summary>
    public int ShardEntries => Entries / ShardCount;

    /// <summary>Rejects a quota that cannot hold sixteen minimum entries, unless it is exactly Off.</summary>
    /// <param name="minimumEntryLength">The codec's smallest complete entry.</param>
    /// <param name="allowOff">Whether the recorded Off state is acceptable here.</param>
    /// <exception cref="ArgumentOutOfRangeException">The quota is too small, negative or a partial Off.</exception>
    public void Validate(int minimumEntryLength, bool allowOff)
    {
        if (allowOff && IsOff)
        {
            return;
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(Bytes, MetadataReserve + ShardCount * (long)minimumEntryLength,
            nameof(Bytes));
        ArgumentOutOfRangeException.ThrowIfLessThan(Entries, ShardCount, nameof(Entries));
    }
}
