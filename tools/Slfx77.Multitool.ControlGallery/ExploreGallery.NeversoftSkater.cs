// SPDX-License-Identifier: 0BSD
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Operations;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed partial class NmtMeshPane
    {
        private const string Skater = "thps3-skater-male-skater-m-skn";
        private const string SkaterOutput = "skater_m-animations.glb";

        private sealed record TrackSet(int Index, string Source, int Offset, int Length, int[] Counts);
        private sealed record TrackTable(string Row, string Base, string Body, TrackSet[] Entries);

        private int[]? ExportTracks(NmtMeshRow row, string format)
        {
            if (row.Reference != Skater || format != "glb" || BankFor(row) is not { } state ||
                !state.Checked.Any(i => state.Bank.Clips[i].MediaId is null))
                return null;
            return state.Checked.Order().ToArray();
        }

        private async Task<byte[]> PreviewBytesAsync(NmtMeshRow row, int? clip, CancellationToken token)
        {
            var model = await ReadAsync(ModelPath(row), token);
            if (row.Reference != Skater || clip is null)
                return model;
            return await AttachTracksAsync(model, [clip.Value], token);
        }

        private async Task SaveSkaterAsync(NmtMeshRow row, int[] indices, string path, bool replace, CancellationToken token)
        {
            var model = await ReadAsync(ModelPath(row), token);
            var result = await AttachTracksAsync(model, indices, token);
            await StagedStreamExport.WriteGeneratedAsync(path, (stream, cancel) => stream.WriteAsync(result, cancel).AsTask(),
                overwrite: replace, cancellationToken: token);
        }

        private async Task<byte[]> AttachTracksAsync(byte[] model, int[] indices, CancellationToken token)
        {
            var path = Path.Combine(_root, "neversoft-mesh-discovery", "skater-tracks.gz");
            var data = await ReadAsync(path, token);
            return await Task.Run(() => PackClips(model, data, indices, token), token);
        }

        // Keep the original skin, mesh, images and idle buffer intact. The active animations
        // reference only the requested clips. Each bank entry has one aligned float block.
        private static byte[] PackClips(byte[] model, byte[] bank, int[] indices, CancellationToken token)
        {
            int size = BinaryPrimitives.ReadInt32LittleEndian(bank);
            var table = JsonSerializer.Deserialize<TrackTable>(bank.AsSpan(4, size), JsonSerializerOptions.Web)
                ?? throw new InvalidDataException("Missing animation index.");
            var raw = bank.AsSpan(4 + size);
            if (table.Row != Skater || !SHA256.HashData(model).AsSpan().SequenceEqual(Convert.FromHexString(table.Base)) ||
                !SHA256.HashData(raw).AsSpan().SequenceEqual(Convert.FromHexString(table.Body)))
                throw new InvalidDataException("The animation bank does not match this skater.");
            var entries = table.Entries.ToDictionary(e => e.Index);
            int headerLength = BinaryPrimitives.ReadInt32LittleEndian(model.AsSpan(12));
            var doc = JsonNode.Parse(model.AsSpan(20, headerLength))!;
            var views = doc["bufferViews"]!.AsArray();
            var accessors = doc["accessors"]!.AsArray();
            var animations = doc["animations"]!.AsArray();
            animations.Clear();
            using var body = new MemoryStream();
            body.Write(model.AsSpan(headerLength + 28));
            foreach (int index in indices)
            {
                token.ThrowIfCancellationRequested();
                if (!entries.TryGetValue(index, out var entry) || entry.Counts.Length != 57)
                    throw new InvalidDataException("Clip does not fit the 29-bone skater.");
                var block = raw.Slice(entry.Offset, entry.Length);
                int view = views.Count;
                views.Add(new JsonObject { ["buffer"] = 0, ["byteOffset"] = body.Length, ["byteLength"] = block.Length });
                body.Write(block);
                var channels = new JsonArray();
                var samplers = new JsonArray();
                int offset = 0;
                for (int i = 0; i < entry.Counts.Length; ++i)
                {
                    int count = entry.Counts[i];
                    bool rotation = i % 2 != 0;
                    int input = accessors.Count;
                    accessors.Add(new JsonObject
                    {
                        ["bufferView"] = view,
                        ["byteOffset"] = offset,
                        ["componentType"] = 5126,
                        ["count"] = count,
                        ["type"] = "SCALAR",
                        ["min"] = new JsonArray(BitConverter.ToSingle(block[offset..])),
                        ["max"] = new JsonArray(BitConverter.ToSingle(block[(offset + 4 * (count - 1))..]))
                    });
                    offset += count * 4;
                    accessors.Add(new JsonObject
                    {
                        ["bufferView"] = view,
                        ["byteOffset"] = offset,
                        ["componentType"] = 5126,
                        ["count"] = count,
                        ["type"] = rotation ? "VEC4" : "VEC3"
                    });
                    offset += count * (rotation ? 16 : 12);
                    samplers.Add(new JsonObject { ["input"] = input, ["output"] = input + 1, ["interpolation"] = "LINEAR" });
                    var target = new JsonObject { ["node"] = 1 + (i + 1) / 2, ["path"] = rotation ? "rotation" : "translation" };
                    channels.Add(new JsonObject { ["sampler"] = i, ["target"] = target });
                }
                if (offset != block.Length)
                    throw new InvalidDataException("Incomplete animation tracks.");
                string label = Path.GetFileNameWithoutExtension(entry.Source);
                animations.Add(new JsonObject
                {
                    ["name"] = entry.Source.Contains("::", StringComparison.Ordinal) ? label + " (anims.pre)" : label,
                    ["extras"] = new JsonObject { ["source"] = entry.Source },
                    ["channels"] = channels,
                    ["samplers"] = samplers
                });
            }
            doc["buffers"]![0]!["byteLength"] = body.Length;
            var header = JsonSerializer.SerializeToUtf8Bytes(doc);
            int padded = (header.Length + 3) & ~3;
            using var file = new MemoryStream();
            using var output = new BinaryWriter(file);
            output.Write(0x46546C67);
            output.Write(2);
            output.Write(checked(28 + padded + (int)body.Length));
            output.Write(padded);
            output.Write(0x4E4F534A);
            output.Write(header);
            for (int i = header.Length; i < padded; i++) { output.Write((byte)32); }
            output.Write((int)body.Length);
            output.Write(0x004E4942);
            body.WriteTo(file);
            return file.ToArray();
        }
    }
}
