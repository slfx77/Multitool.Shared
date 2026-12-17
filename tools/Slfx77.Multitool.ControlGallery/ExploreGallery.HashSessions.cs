// SPDX-License-Identifier: 0BSD
using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private static readonly JsonSerializerOptions ReviewSessionJson = new() { WriteIndented = true };
    private static readonly string[] FullReviewSource = ["t2/"];

    private sealed record HashReviewState(Dictionary<string, string> Confirmed, string[] Skipped,
        string? CurrentHash, string? BuildsDir, string? CandidatesPath, string? ReviewMode, string? CandidatesSha256);

    private sealed class ReviewQueue(string mode, string title, Dictionary<string, ReviewItem> rows,
        string? digest = null, bool generated = false)
    {
        public string Mode { get; } = mode;
        public string Title { get; } = title;
        public Dictionary<string, ReviewItem> Rows { get; } = rows;
        public bool Practice { get; } = generated;
        public string? Digest { get; } = digest;
        public Dictionary<string, string> Answers { get; } = [];
        public string? Current { get; set; }
        public string Folder { get; set; } = "t2/";
        public string Original(string key) => Rows[key].Raw ?? key;

        public HashReviewState Snapshot() => new(
            Answers.Where(a => a.Value.Length > 0).ToDictionary(a => Original(a.Key), a => a.Value),
            Answers.Where(a => a.Value.Length == 0).Select(a => Original(a.Key)).ToArray(),
            Current is null ? null : Original(Current), Folder.TrimEnd('/'),
            Mode == "local" ? Title : Practice ? "review_candidates.json" : null, Mode, Digest);

        public Dictionary<string, string> Validate(HashReviewState state, HashSet<(string, string)> aliases)
        {
            if (state.Confirmed is null || state.Skipped is null ||
                (state.ReviewMode is not null && state.ReviewMode != Mode) ||
                (state.CandidatesSha256 is not null && state.CandidatesSha256 != Digest))
            {
                throw new InvalidDataException("Open the matching candidates before loading this session.");
            }
            var imported = new Dictionary<string, string>();
            void Check(string spelling, string value)
            {
                string key = CanonicalKey(spelling);
                if (!Rows.ContainsKey(key) || !imported.TryAdd(key, value))
                {
                    throw new InvalidDataException($"Unknown or repeated decision for {key}.");
                }
                if (!Practice && aliases.Contains((key, value)))
                {
                    throw new InvalidDataException("Generated aliases can only be restored in Practice.");
                }
            }
            foreach (var (key, value) in state.Confirmed)
            {
                if (string.IsNullOrWhiteSpace(value))
                {
                    throw new InvalidDataException("A confirmed name is missing.");
                }
                Check(key, value);
            }
            foreach (var key in state.Skipped)
            {
                Check(key, "");
            }
            if (state.CurrentHash is not null && !Rows.ContainsKey(CanonicalKey(state.CurrentHash)))
            {
                throw new InvalidDataException("The saved position belongs to another candidate list.");
            }
            return imported;
        }
    }

    private static string CanonicalKey(string key)
    {
        var hex = key?.StartsWith("0x", StringComparison.OrdinalIgnoreCase) == true ? key[2..] : key;
        if (hex is null || hex.Length is < 1 or > 8 || !uint.TryParse(hex, NumberStyles.AllowHexSpecifier,
                CultureInfo.InvariantCulture, out uint value))
        {
            throw new InvalidDataException("Expected a hexadecimal hash.");
        }
        return $"0x{value:X8}";
    }

    private static bool IsKnownKey(byte[] bytes, string key)
    {
        uint value = uint.Parse(key.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        int lo = 0, hi = bytes.Length / 4;
        while (lo < hi)
        {
            int mid = lo + (hi - lo) / 2;
            uint probe = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(mid * 4));
            if (probe == value)
            {
                return true;
            }
            if (probe < value)
            {
                lo = mid + 1;
            }
            else
            {
                hi = mid;
            }
        }
        return false;
    }

    private static ReadOnlyMemory<byte> ReviewJsonContent(byte[] bytes) =>
        bytes.AsSpan().StartsWith("\uFEFF"u8) ? bytes.AsMemory(3) : bytes.AsMemory();

    private static ReviewQueue OpenReviewQueue(byte[] bytes, string file)
    {
        using var doc = JsonDocument.Parse(ReviewJsonContent(bytes));
        var root = doc.RootElement;
        var rows = new Dictionary<string, ReviewItem>();
        foreach (var entry in root.GetProperty("hashes").EnumerateObject())
        {
            var key = CanonicalKey(entry.Name);
            var row = entry.Value;
            string type = row.TryGetProperty("type", out var kind) ? kind.GetString() ?? "unknown" : "unknown";
            string[] files = row.TryGetProperty("files", out var paths)
                ? paths.EnumerateArray().Select(p => p.GetString() ?? "").ToArray() : [];
            var choices = new List<ReviewCandidate>();
            if (row.TryGetProperty("candidates", out var names))
            {
                foreach (var choice in names.EnumerateArray())
                {
                    string name = choice.GetProperty("name").GetString() ?? "";
                    if (string.IsNullOrWhiteSpace(name))
                    {
                        throw new InvalidDataException("Missing candidate name.");
                    }
                    int length = choice.GetProperty("length").GetInt32();
                    choices.Add(new ReviewCandidate(name, choice.GetProperty("score").GetInt32(), length));
                }
            }
            rows.Add(key, new ReviewItem(type, files, choices.ToArray(), entry.Name));
        }
        bool generated = root.TryGetProperty("practice", out var practice) && practice.ValueKind == JsonValueKind.True;
        return new ReviewQueue("local", file, rows, Convert.ToHexStringLower(SHA256.HashData(bytes)), generated);
    }
}
