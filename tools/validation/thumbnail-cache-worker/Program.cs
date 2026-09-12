using System.Globalization;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;

/// <summary>Runs bounded cache requests in independent processes for quota and OS-lease verification.</summary>
internal static class Program
{
    /// <summary>Writes or verifies deterministic entries, or retains a test-owned lease until the harness terminates it.</summary>
    /// <param name="args">Mode, cache root, writer identity, request count, byte limit, entry limit and optional barrier file.</param>
    /// <returns>Zero on success; input, cache or pixel failures propagate as a failing probe process.</returns>
    private static int Main(string[] args)
    {
        if (args.Length < 2) throw new ArgumentException("A mode and an isolated cache path are required.");
        if (args[0] == "hold")
        {
            var directory = Path.Combine(Path.GetFullPath(args[1]), "00");
            Directory.CreateDirectory(directory);
            using var held = new FileStream(Path.Combine(directory, ".lease"), FileMode.OpenOrCreate,
                FileAccess.ReadWrite, FileShare.None);
            Console.WriteLine("READY");
            Console.Out.Flush();
            Thread.Sleep(Timeout.Infinite);
            return 0;
        }
        if (args.Length is < 6 or > 7 || args[0] is not ("write" or "read"))
            throw new ArgumentException("Use write/read root identity count byte-limit entry-limit [barrier].");
        var count = int.Parse(args[3], CultureInfo.InvariantCulture);
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, 10000);
        var bytes = long.Parse(args[4], CultureInfo.InvariantCulture);
        var entries = int.Parse(args[5], CultureInfo.InvariantCulture);
        var cache = new ThumbnailDiskCache(args[1], bytes, entries);
        if (args.Length == 7) WaitForBarrier(args[6]);
        var value = SHA256.HashData(Encoding.UTF8.GetBytes(args[2]))[0];
        var pixels = new byte[8 * 8 * 4];
        pixels.AsSpan().Fill(value);
        var image = new DecodedImage(8, 8, pixels);
        var hits = 0;
        var started = Stopwatch.GetTimestamp();
        for (var index = 0; index < count; index++)
        {
            var key = new ThumbnailCacheKey(Encoding.UTF8.GetBytes("worker-v1|" + args[2] + "|" +
                index.ToString(CultureInfo.InvariantCulture)));
            if (args[0] == "write")
            {
                if (!cache.TryStore(key, image)) throw new IOException(cache.LastError ?? "The cache declined an eligible probe image.");
            }
            else if (cache.TryRead(key) is { } hit)
            {
                if (hit.Width != 8 || hit.Height != 8 || !hit.Pixels.Span.SequenceEqual(pixels))
                    throw new InvalidDataException("A probe cache hit contained incorrect pixels.");
                hits++;
            }
        }
        Console.WriteLine(JsonSerializer.Serialize(new { mode = args[0], requests = count, hits, recoveryScans = cache.RecoveryScans, milliseconds = Stopwatch.GetElapsedTime(started).TotalMilliseconds }));
        return 0;
    }

    /// <summary>Synchronizes independently started writers with a bounded external file barrier.</summary>
    private static void WaitForBarrier(string path)
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (!File.Exists(path))
        {
            if (DateTime.UtcNow >= deadline) throw new TimeoutException("The cache probe barrier was not released.");
            Thread.Sleep(10);
        }
    }
}
