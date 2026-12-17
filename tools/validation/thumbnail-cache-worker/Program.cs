using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;

/// <summary>Exercises the production cache through a bounded JSON-line protocol in a harness-owned process.</summary>
internal static class Program
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Opens one real cache instance, reports loaded binaries, and executes at most 64 bounded requests.</summary>
    /// <param name="args">session, isolated root, byte quota or default, and entry quota or default.</param>
    /// <returns>Zero after an explicit exit request; two for a protocol or cache failure.</returns>
    private static async Task<int> Main(string[] args)
    {
        using var exceptionTrace = new ThumbnailCacheProbeExceptionTrace();
        using var lifetime = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        try
        {
            if (args.Length != 4 || args[0] != "session")
                throw new ArgumentException("Use session root byte-limit|default entry-limit|default.");
            var cache = args[2] == "default" && args[3] == "default"
                ? new ThumbnailDiskCache(args[1])
                : new ThumbnailDiskCache(args[1], long.Parse(args[2], CultureInfo.InvariantCulture),
                    int.Parse(args[3], CultureInfo.InvariantCulture));
            Emit(new { kind = "ready", protocol = 2, pid = Environment.ProcessId,
                maximumBytes = cache.MaximumBytes, maximumEntries = cache.MaximumEntries,
                worker = Binary(Assembly.GetExecutingAssembly()), core = Binary(typeof(ThumbnailDiskCache).Assembly) });
            for (var ordinal = 0; ordinal < 64; ordinal++)
            {
                // Console's synchronized TextReader can block synchronously even through ReadLineAsync.
                // A single background read plus WaitAsync bounds the session without waiting for another input byte.
                var line = await Task.Run(ReadBoundedLine).WaitAsync(lifetime.Token);
                if (line is null) throw new EndOfStreamException("An explicit exit request is required.");
                if (line.Length > 65536) throw new InvalidDataException("A request exceeds the protocol limit.");
                var request = JsonSerializer.Deserialize<ThumbnailCacheProbeRequest>(line, Json)
                    ?? throw new InvalidDataException("A request is required.");
                if (request.Op == "exit") { Emit(new { kind = "bye", id = request.Id }); return 0; }
                request.Validate();
                using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
                if (request.CancelAfterMs > 0) cancellation.CancelAfter(request.CancelAfterMs);
                var token = cancellation.Token;
                Emit(new { kind = "armed", id = request.Id });
                if (request.Barrier is { } barrier) await WaitForBarrier(barrier, token);
                var started = Stopwatch.GetTimestamp();
                Emit(new { kind = "started", id = request.Id, timestamp = started });
                var removed = 0L;
                try
                {
                    var hits = new HashSet<string>(StringComparer.Ordinal);
                    var writes = 0;
                    var refused = 0;
                    var off = 0;
                    long pictureBytes = 0, pictureCount = 0;
                    var scansBefore = cache.RecoveryScans;
                    var progress = new RemovalCounter(request.CancelAfterRemovals, cancellation, count => removed = count);
                    if (request.Op == "hold") await HoldFixtureLease(cache.StoragePath, request, token);
                    else if (request.Op == "clear") cache.Clear(progress, token);
                    else if (request.Op == "usage")
                    {
                        // This instance's own measurement, so a stale catalog would show here.
                        var usage = cache.MeasureUsage(token);
                        pictureBytes = usage.PictureBytes;
                        pictureCount = usage.PictureCount;
                    }
                    else if (request.Op == "limit")
                        ThumbnailDiskCache.ApplyLimit(cache.StoragePath, request.LimitBytes, request.LimitEntries,
                            progress, token);
                    else
                    {
                        for (var round = 0; round < request.Rounds; round++)
                        {
                            foreach (var identity in request.Keys)
                            {
                                token.ThrowIfCancellationRequested();
                                var key = Key(identity);
                                var pixels = Pixels(identity, request.Width, request.Height);
                                if (request.Op == "write")
                                {
                                    // A full cache refuses without evicting; refusals are counted, never failures.
                                    switch (cache.Store(key, new DecodedImage(request.Width, request.Height, pixels), token))
                                    {
                                        case ThumbnailStoreOutcome.Stored or ThumbnailStoreOutcome.AlreadyStored: writes++; break;
                                        case ThumbnailStoreOutcome.Full: refused++; break;
                                        case ThumbnailStoreOutcome.Off: off++; break;
                                        default: throw new IOException(cache.LastError ?? "An eligible probe image was declined.");
                                    }
                                }
                                else if (cache.TryRead(key, token) is { } hit)
                                {
                                    if (hit.Width != request.Width || hit.Height != request.Height ||
                                        !hit.Pixels.Span.SequenceEqual(pixels))
                                        throw new InvalidDataException("A hit has the wrong identity, dimensions or pixels.");
                                    hits.Add(identity);
                                }
                                else if (cache.LastError is { } error) throw new IOException(error);
                            }
                            if (request.DelayMs > 0) await Task.Delay(request.DelayMs, token);
                        }
                    }
                    Emit(new { kind = "result", id = request.Id, status = "ok", hits = hits.Order().ToArray(), writes,
                        refused, off, removed, pictureBytes, pictureCount, requests = request.Keys.Length * request.Rounds,
                        recoveryScans = cache.RecoveryScans, recoveryScanDelta = cache.RecoveryScans - scansBefore,
                        maximumBytes = cache.MaximumBytes, maximumEntries = cache.MaximumEntries, isOff = cache.IsOff,
                        started, completed = Stopwatch.GetTimestamp(),
                        milliseconds = Stopwatch.GetElapsedTime(started).TotalMilliseconds });
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    Emit(new { kind = "result", id = request.Id, status = "canceled", removed,
                        milliseconds = Stopwatch.GetElapsedTime(started).TotalMilliseconds });
                    lifetime.Token.ThrowIfCancellationRequested();
                }
            }
            throw new InvalidDataException("The session request limit was exceeded.");
        }
        catch (Exception error)
        {
            Emit(new { kind = "failure", error = error.GetType().Name, message = error.Message });
            return 2;
        }
    }

    /// <summary>Identifies the actual loaded managed assembly with a streamed SHA-256 digest.</summary>
    private static object Binary(Assembly assembly)
    {
        using var stream = File.OpenRead(assembly.Location);
        return new { name = Path.GetFileName(assembly.Location), sha256 = Convert.ToHexStringLower(SHA256.HashData(stream)) };
    }

    /// <summary>Emits and flushes one bounded event before waiting for further harness actions.</summary>
    private static void Emit(object value)
    {
        Console.WriteLine(JsonSerializer.Serialize(value, Json));
        Console.Out.Flush();
    }

    /// <summary>Reads at most one bounded line on a background worker; the main session independently bounds the wait.</summary>
    /// <returns>A complete request, or null for clean EOF before a new frame.</returns>
    /// <exception cref="InvalidDataException">A request exceeds the character limit.</exception>
    /// <exception cref="EndOfStreamException">Input closes during an incomplete frame.</exception>
    private static string? ReadBoundedLine()
    {
        var line = new StringBuilder();
        while (line.Length <= 65536)
        {
            var next = Console.In.Read();
            if (next < 0)
                return line.Length == 0 ? null : throw new EndOfStreamException("Input closed inside a request frame.");
            if (next == '\n') return line.ToString().TrimEnd('\r');
            line.Append((char)next);
        }
        throw new InvalidDataException("A request exceeds the protocol limit.");
    }

    /// <summary>Creates a key from the documented independent fixture encoding.</summary>
    private static ThumbnailCacheKey Key(string identity) => new(Encoding.UTF8.GetBytes("worker-v2|" + identity));

    /// <summary>Creates pixels specific to the complete identity, not merely its writer or display name.</summary>
    private static byte[] Pixels(string identity, int width, int height)
    {
        var pattern = SHA256.HashData(Encoding.UTF8.GetBytes("pixels-v2|" + identity));
        var pixels = new byte[checked(width * height * 4)];
        for (var index = 0; index < pixels.Length; index++) pixels[index] = pattern[index & 31];
        return pixels;
    }

    /// <summary>Waits at most ten seconds for all independently running workers to arm.</summary>
    private static async Task WaitForBarrier(string path, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        while (!File.Exists(path)) await Task.Delay(10, timeout.Token);
    }

    /// <summary>Holds a real exclusive shard lease, optionally leaving interrupted-mutation fixtures.</summary>
    /// <remarks>The harness kills only this owned process after observing held. Dirty state and partial files
    /// are fault-injected under the OS lease; this does not interrupt TryStore at a particular instruction.</remarks>
    private static async Task HoldFixtureLease(string root, ThumbnailCacheProbeRequest request, CancellationToken token)
    {
        var shard = (Convert.FromHexString(Key(request.Keys[0]).Digest)[0] & 15).ToString("x2", CultureInfo.InvariantCulture);
        var directory = Path.Combine(root, shard);
        Directory.CreateDirectory(directory);
        using var held = new FileStream(Path.Combine(directory, ".lease"), FileMode.OpenOrCreate,
            FileAccess.ReadWrite, FileShare.None);
        if (request.Dirty)
        {
            var state = new byte[25];
            "MTSTATE1"u8.CopyTo(state);
            Guid.NewGuid().TryWriteBytes(state.AsSpan(8, 16));
            state[24] = 1;
            WriteFaultFixture(Path.Combine(directory, ".state"), state);
            WriteFaultFixture(Path.Combine(directory, ".state.new"), [1, 2, 3]);
            WriteFaultFixture(Path.Combine(directory, ".pending-" + Guid.NewGuid().ToString("N") + ".tmp"), [4, 5, 6]);
        }
        Emit(new { kind = "held", id = request.Id, shard, dirty = request.Dirty });
        await Task.Delay(Timeout.InfiniteTimeSpan, token);
    }

    /// <summary>Counts removals reported synchronously by the cache and cancels the request after a chosen count.</summary>
    /// <param name="cancelAfter">Cancels once this many removals are reported; zero never cancels.</param>
    /// <param name="cancellation">The request's own cancellation source.</param>
    /// <param name="removed">Receives the running count.</param>
    private sealed class RemovalCounter(int cancelAfter, CancellationTokenSource cancellation, Action<long> removed)
        : IProgress<ThumbnailCacheProgress>
    {
        /// <summary>Records one removal and cancels at the chosen count.</summary>
        public void Report(ThumbnailCacheProgress value)
        {
            removed(value.Removed);
            if (cancelAfter > 0 && value.Removed >= cancelAfter) cancellation.Cancel();
        }
    }

    /// <summary>Flushes one deliberately incomplete cache-owned artifact while holding its shard exclusively.</summary>
    private static void WriteFaultFixture(string path, byte[] data)
    {
        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        stream.Write(data);
        stream.Flush(flushToDisk: true);
    }
}
