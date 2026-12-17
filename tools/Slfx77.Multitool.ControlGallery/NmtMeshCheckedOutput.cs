// SPDX-License-Identifier: 0BSD
using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace Slfx77.Multitool.ControlGallery;
internal sealed record NmtCheckedArtifacts(string[] BitOrder, Dictionary<string, Dictionary<string, Dictionary<string, CheckedMeshArtifact>>> Selections);
internal sealed record CheckedMeshArtifact(string File, int Bytes, string Sha256, string? Pack, string? Url);
/// <summary>Reconstructs byte-identical native conversion outputs from the private review's shared base files and deltas.</summary>
internal static class CheckedMeshOutput
{
    public static async Task<byte[]> ReadAsync(string root, CheckedMeshArtifact artifact, CancellationToken token)
    {
        var file = Path.GetFullPath(artifact.Pack ?? artifact.Url ?? throw new InvalidDataException("Missing output path."), root);
        if (!file.StartsWith(Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Invalid output path.");
        using var input = File.OpenRead(file);
        using var gzip = new GZipStream(input, CompressionMode.Decompress);
        using var bytes = new MemoryStream();
        await gzip.CopyToAsync(bytes, token);
        var raw = bytes.ToArray();
        byte[] value = artifact.Pack is null ? raw : MaterializePack(raw, artifact, token);
        if (value.Length != artifact.Bytes || !Convert.ToHexString(SHA256.HashData(value)).Equals(artifact.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The checked mesh output did not match its native original.");
        return value;
    }

    private static byte[] MaterializePack(byte[] packed, CheckedMeshArtifact artifact, CancellationToken token)
    {
        int header = BinaryPrimitives.ReadInt32LittleEndian(packed), start = checked(4 + header);
        using var metadata = JsonDocument.Parse(packed.AsMemory(4, header));
        var path = new HashSet<string>();
        return Read(artifact.Sha256);
        byte[] Read(string hash)
        {
            token.ThrowIfCancellationRequested();
            if (!path.Add(hash))
                throw new InvalidDataException("Cyclic mesh delta.");
            var entry = metadata.RootElement.GetProperty(hash);
            var chunk = packed.AsSpan(checked(start + entry[0].GetInt32()), entry[1].GetInt32());
            return entry[2].ValueKind == JsonValueKind.Null ? chunk.ToArray() : ApplyDelta(Read(entry[2].GetString()!), chunk);
        }
    }

    private static byte[] ApplyDelta(byte[] original, ReadOnlySpan<byte> delta)
    {
        int offset = 0, written = 0;
        if (ReadLength(delta, ref offset) != original.Length)
            throw new InvalidDataException("Incorrect base mesh.");
        var result = new byte[ReadLength(delta, ref offset)];
        while (offset < delta.Length)
        {
            int op = delta[offset++];
            if ((op & 128) == 0)
            {
                if (op == 0)
                    throw new InvalidDataException("Empty mesh delta command.");
                delta.Slice(offset, op).CopyTo(result.AsSpan(written, op));
                offset += op;
                written += op;
            }
            else
            {
                int from = 0, count = 0;
                for (int bit = 0; bit < 7; bit++)
                {
                    if ((op & (1 << bit)) == 0)
                        continue;
                    int value = delta[offset++];
                    if (bit < 4)
                        from |= value << (8 * bit);
                    else
                        count |= value << (8 * (bit - 4));
                }

                if (count == 0)
                    count = 65536;
                original.AsSpan(from, count).CopyTo(result.AsSpan(written, count));
                written += count;
            }
        }

        if (written != result.Length)
            throw new InvalidDataException("Incomplete mesh output.");
        return result;
    }

    private static int ReadLength(ReadOnlySpan<byte> data, ref int offset)
    {
        long length = 0;
        for (int shift = 0; shift <= 28; shift += 7)
        {
            int next = data[offset++];
            length |= (long)(next & 127) << shift;
            if ((next & 128) == 0)
                return checked((int)length);
        }

        throw new InvalidDataException("Invalid mesh output size.");
    }
}
