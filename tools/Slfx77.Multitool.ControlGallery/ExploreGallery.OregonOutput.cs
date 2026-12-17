// SPDX-License-Identifier: 0BSD
using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    // Mirror Oregon Trail Viewer's Win95 output layout using the review's captured resources.
    // An indexed string block and an RCDATA item share a CSV only with their own kind,
    // module and language. Loose recordings and songs each have a separate source directory.
    private sealed partial class OregonAssetsPane
    {
        private sealed record OutputFile(string Path, OregonResource[] Inputs, string? Manifest = null);

        private static string ModuleFolder(OregonResource row) => Path.Combine(
            row.ModuleDir ?? "OREGON32.DLL-f0a7df8cb5361dfe", $"language-{row.Lang:x4}");

        private static string ConversionPath(OregonResource row)
        {
            if (row.Kind == "LooseMid")
            {
                return Path.Combine(row.Directory!, "default", "audio", Path.ChangeExtension(row.Id, ".wav"));
            }
            if (row.Kind == "LooseWav")
            {
                string name = Path.GetFileNameWithoutExtension(row.Id) + Path.GetExtension(row.Id).ToLowerInvariant();
                return Path.Combine(row.Directory!, "default", "audio", "wave", name + ".wav");
            }
            string root = ModuleFolder(row), module = row.ModuleName!;
            return row.Kind switch
            {
                "StringTable" => Path.Combine(root, "strings", module + ".csv"),
                "RcDataText" => Path.Combine(root, "text", module + ".csv"),
                "EmbeddedWav" => Path.Combine(root, "audio", module, $"wav_{row.Name.GetInt32():x4}.wav"),
                "Cursor" => Path.Combine(root, "cursors", module, $"cursor_{row.Name.GetInt32():x4}.png"),
                "Icon" => Path.Combine(root, "icons", module, row.Image!.File),
                _ when row.Image is not null => Path.Combine(root, "images", module, row.Image.File),
                _ => throw new InvalidDataException($"Unsupported conversion for {row.Id}.")
            };
        }

        private static IEnumerable<OutputFile> PlanOutputs(OregonResource[] rows, bool convert)
        {
            if (!convert)
            {
                foreach (var row in rows)
                {
                    yield return new OutputFile(row.OriginalPath, [row]);
                }
                yield break;
            }

            foreach (var group in rows.GroupBy(ConversionPath, StringComparer.OrdinalIgnoreCase))
            {
                var first = group.First();
                if (first.Kind is "StringTable" or "RcDataText")
                {
                    yield return new OutputFile(group.Key, group.OrderBy(r => r.Name.GetInt32()).ToArray());
                }
                else
                {
                    yield return new OutputFile(group.Key, [group.Single()]);
                }
            }
            foreach (var row in rows.Where(r => r.ModuleName is not null).DistinctBy(ModuleFolder))
            {
                yield return new OutputFile(Path.Combine(ModuleFolder(row), $"manifest_{row.ModuleName}.csv"), [],
                    row.ModuleDir is null ? "manifest.csv" : "exe-manifest.csv");
            }
        }

        private string ResourceText(OregonResource row) =>
            CodePagesEncodingProvider.Instance.GetEncoding(1252)!.GetString(_data, row.Start, row.Size).TrimEnd('\0');

        private List<(int Id, string Value)> Strings(OregonResource row)
        {
            var bytes = _data.AsSpan(row.Start, row.Size);
            int start = (row.Name.GetInt32() - 1) * 16;
            var result = new List<(int, string)>();
            for (int slot = 0; slot < 16 && bytes.Length >= 2; slot++)
            {
                int length = BinaryPrimitives.ReadUInt16LittleEndian(bytes) * 2;
                bytes = bytes[2..];
                if (length > bytes.Length)
                {
                    throw new InvalidDataException("Truncated Win95 string table.");
                }
                if (length > 0)
                {
                    result.Add((start + slot, Encoding.Unicode.GetString(bytes[..length])));
                    bytes = bytes[length..];
                }
            }
            return result;
        }

        private byte[] TableBytes(OregonResource[] rows, CancellationToken token)
        {
            static string Quote(string value) => value.IndexOfAny([',', '"', '\n', '\r']) < 0
                ? value : "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
            bool strings = rows[0].Kind == "StringTable";
            var output = new StringBuilder(strings ? "\uFEFFblock_id,string_id,value\r\n" : "\uFEFFresource_id,label,text\r\n");
            foreach (var row in rows)
            {
                token.ThrowIfCancellationRequested();
                if (strings)
                {
                    foreach (var (id, text) in Strings(row))
                    {
                        output.Append(CultureInfo.InvariantCulture, $"{row.Name.GetInt32()},{id},{Quote(text)}\r\n");
                    }
                }
                else
                {
                    output.Append(Quote(OregonResource.Identifier(row.Name))).Append(',').Append(Quote(row.TextLabel ?? ""))
                        .Append(',').Append(Quote(ResourceText(row))).Append("\r\n");
                }
            }
            return Encoding.UTF8.GetBytes(output.ToString());
        }

        // RT_GROUP_CURSOR names a member by ordinal within this module and language.
        // The Win95 sample is monochrome with a four-byte hotspot before the DIB.
        private DecodedImage CursorImage(OregonResource row, CancellationToken token)
        {
            var group = _data.AsSpan(row.Start, row.Size);
            int id = BinaryPrimitives.ReadUInt16LittleEndian(group[18..]);
            var member = _items.Select(tile => tile.Reference).Single(r => r.ModuleName == row.ModuleName &&
                r.Lang == row.Lang && r.Type.ValueKind == System.Text.Json.JsonValueKind.Number && r.Type.GetInt32() == 1 &&
                r.Name.ValueKind == System.Text.Json.JsonValueKind.Number && r.Name.GetInt32() == id);
            var dib = _data.AsSpan(member.Start + 4, member.Size - 4);
            int width = BinaryPrimitives.ReadInt32LittleEndian(dib[4..]);
            int height = BinaryPrimitives.ReadInt32LittleEndian(dib[8..]) / 2;
            int table = BinaryPrimitives.ReadInt32LittleEndian(dib);
            if (width is <= 0 or > 256 || height is <= 0 or > 256 || table != 40 ||
                BinaryPrimitives.ReadUInt16LittleEndian(dib[14..]) != 1)
            {
                throw new InvalidDataException("Expected the Win95 monochrome cursor.");
            }
            int stride = ((width + 31) / 32) * 4;
            int xor = table + 8, andMask = xor + stride * height;
            var pixels = new byte[width * height * 4];
            for (int y = 0; y < height; y++)
            {
                token.ThrowIfCancellationRequested();
                for (int x = 0; x < width; x++)
                {
                    int index = (height - y - 1) * stride + x / 8, bit = 128 >> (x % 8);
                    if ((dib[andMask + index] & bit) != 0)
                    {
                        continue;
                    }
                    int color = table + ((dib[xor + index] & bit) != 0 ? 4 : 0);
                    int pixel = (y * width + x) * 4;
                    pixels[pixel] = dib[color + 2];
                    pixels[pixel + 1] = dib[color + 1];
                    pixels[pixel + 2] = dib[color];
                    pixels[pixel + 3] = 255;
                }
            }
            return new DecodedImage(width, height, pixels);
        }
    }
}
