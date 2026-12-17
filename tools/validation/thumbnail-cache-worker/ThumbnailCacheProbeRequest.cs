/// <summary>A bounded command sent by the separate-process acceptance harness.</summary>
internal sealed class ThumbnailCacheProbeRequest
{
    public int Id { get; init; }
    public string Op { get; init; } = "";
    public string[] Keys { get; init; } = Array.Empty<string>();
    public int Width { get; init; } = 8;
    public int Height { get; init; } = 8;
    public int Rounds { get; init; } = 1;
    public int DelayMs { get; init; }
    public int CancelAfterMs { get; init; }
    public string? Barrier { get; init; }
    public bool Dirty { get; init; }
    public long LimitBytes { get; init; }
    public int LimitEntries { get; init; }
    public int CancelAfterRemovals { get; init; }

    /// <summary>Rejects unbounded messages before allocating pixels or invoking the real cache.</summary>
    /// <exception cref="ArgumentException">The command, dimensions, counts or fixture identifiers are invalid.</exception>
    public void Validate()
    {
        if (Op is not ("read" or "write" or "clear" or "hold" or "limit" or "usage") || Id < 1 ||
            Keys.Length > 512 || Keys.Any(key => string.IsNullOrWhiteSpace(key) || key.Length > 256) ||
            (Rounds is < 1 or > 16) || Keys.Length * Rounds > 4096 ||
            (Width is < 1 or > 2048) || (Height is < 1 or > 2048) ||
            (DelayMs is < 0 or > 100) || (CancelAfterMs is < 0 or > 5000) ||
            ((Op is "read" or "write") && Keys.Length == 0) || (Op == "hold" && Keys.Length != 1) ||
            (LimitBytes is < 0 or > 1L << 40) || LimitEntries < 0 || (CancelAfterRemovals is < 0 or > 4096) ||
            (Op == "usage" && Keys.Length != 0) ||
            (Op == "limit" && (Keys.Length != 0 || (LimitBytes == 0) != (LimitEntries == 0))))
            throw new ArgumentException("Invalid bounded cache probe request.");
    }
}
