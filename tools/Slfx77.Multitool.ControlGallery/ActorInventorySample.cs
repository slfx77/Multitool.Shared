// SPDX-License-Identifier: 0BSD
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Replays the small base-plugin snapshot used by both Actors demos.</summary>
internal sealed record ActorInventorySample(string Plugin, Dictionary<string, string> Owners,
    Dictionary<string, string> Unresolved, Dictionary<string, ActorInventorySample.Entry[]> Sources,
    Dictionary<string, ActorInventorySample.ItemList> Lists, Dictionary<string, ActorInventorySample.Form> Forms)
{
    internal sealed record Entry(string Id, int Count, int Level = 1);
    internal sealed record ItemList(int Flags, int Chance, Entry[] Entries);
    internal sealed record Form(string Name, string Editor, string Type)
    {
        internal string Title => Name.Length > 0 ? Name : Editor;
    }

    internal static readonly Lazy<ActorInventorySample> Current = new(() =>
    {
        using var stream = typeof(ActorInventorySample).Assembly.GetManifestResourceStream("ActorInventorySample")!;
        return JsonSerializer.Deserialize<ActorInventorySample>(stream, JsonSerializerOptions.Web)!;
    });

    // Input is the verified acyclic subset of LVLI records (depth <= 4, no global overrides).
    internal static Entry[] Eligible(ItemList list, int level)
    {
        if ((list.Flags & 4) != 0) { return list.Entries; }
        var choices = list.Entries.Where(e => e.Level <= level && e.Count > 0).ToArray();
        if ((list.Flags & 1) != 0 || choices.Length == 0) { return choices; }
        int tier = choices.Max(e => e.Level);
        return choices.Where(e => e.Level == tier).ToArray();
    }

    internal List<Entry> Generate(string actor, int level, uint seed)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(level, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(level, 65535);
        List<Entry> rows = [];
        ulong counter = 0;
        foreach (var entry in Sources[Owners[actor]]) { Expand(entry, 1, 0); }
        return rows;

        // Match Bethesda's inventory-preview-sha256-v1 for this fixture.
        uint Draw()
        {
            Span<byte> input = stackalloc byte[12];
            BinaryPrimitives.WriteUInt32LittleEndian(input, seed);
            BinaryPrimitives.WriteUInt64LittleEndian(input[4..], counter++);
            Span<byte> hash = stackalloc byte[32];
            SHA256.HashData(input, hash);
            return BinaryPrimitives.ReadUInt32LittleEndian(hash);
        }

        int Choose(int length)
        {
            uint limit = unchecked(0u - (uint)length) % (uint)length;
            uint word;
            do { word = Draw(); } while (word < limit);
            return (int)(word % length);
        }

        void Expand(Entry declaration, int multiplier, int depth)
        {
            if (depth > 4 || rows.Count >= 2048) { throw new InvalidDataException("Inventory exceeds sample limits."); }
            int count = checked(declaration.Count * multiplier);
            if (!Lists.TryGetValue(declaration.Id, out var list))
            {
                rows.Add(new Entry(declaration.Id, count));
                return;
            }
            var choices = Eligible(list, level);
            if (choices.Length == 0) { return; }
            bool all = (list.Flags & 4) != 0;
            bool each = !all && (list.Flags & 2) != 0;
            for (int i = 0; i < (each ? count : 1); i++)
            {
                if (list.Chance >= 100 || list.Chance > 0 && Draw() / 4294967296.0 < list.Chance / 100.0) { continue; }
                if (all)
                {
                    foreach (var child in choices) { Expand(child, count, depth + 1); }
                }
                else { Expand(choices[Choose(choices.Length)], each ? 1 : count, depth + 1); }
            }
        }
    }
}
