namespace Slfx77.Multitool.Media.Models.Import;

/// <summary>Admission limits applied before parsing buffers or allocating normalized scene payloads.</summary>
public sealed record SceneGlbImportLimits
{
    /// <summary>Maximum complete GLB byte count, including its JSON and embedded resources.</summary>
    public int MaximumInputBytes { get; init; } = 256 * 1024 * 1024;

    /// <summary>Maximum UTF-8 JSON chunk size.</summary>
    public int MaximumJsonBytes { get; init; } = 16 * 1024 * 1024;

    /// <summary>Maximum entries in one source object collection, including nodes and accessors.</summary>
    public int MaximumCollectionCount { get; init; } = 100_000;

    /// <summary>Maximum accumulated numeric, image, metadata and collection payload, including construction copies.</summary>
    public long MaximumDecodedBytes { get; init; } = 512L * 1024 * 1024;

    /// <summary>Maximum decoded pixels in one embedded image.</summary>
    public long MaximumImagePixels { get; init; } = 16L * 1024 * 1024;

    /// <summary>Rejects unusable limits before inspecting source data.</summary>
    internal void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(MaximumInputBytes, 20);
        ArgumentOutOfRangeException.ThrowIfLessThan(MaximumJsonBytes, 2);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaximumCollectionCount);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaximumDecodedBytes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaximumImagePixels);
    }
}
