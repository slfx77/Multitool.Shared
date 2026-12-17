// SPDX-License-Identifier: 0BSD
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed partial class OregonAssetsPane
    {
        private const string ProgramModule = "Oregon32.exe";
        private string _module = Module;
        private readonly string _root;
        private readonly Dictionary<string, Recording> _recordings = new(StringComparer.Ordinal);
        private sealed record Recording(string Name, int Rate, int Channels, int Frames, int[] Peaks,
            string Directory, int Size, string Sha256);

        private sealed record LooseFile(string Name, byte[] Original, string Directory);
        private static OregonResource[] ReadLooseFiles(string root, MemoryStream data)
        {
            var path = Path.Combine(root, "extra-files.json.gz");
            if (!File.Exists(path)) return [];
            using var input = File.OpenRead(path);
            using var index = new GZipStream(input, CompressionMode.Decompress);
            var files = JsonSerializer.Deserialize<LooseFile[]>(index, JsonSerializerOptions.Web)!;
            return files.Select(file =>
            {
                var start = checked((int)data.Length);
                data.Write(file.Original);
                return new OregonResource(file.Name, "File", JsonSerializer.SerializeToElement("File"),
                    JsonSerializer.SerializeToElement(file.Name), 0, file.Original.Length, start, false, null,
                    $"{file.Original.Length:N0} bytes", file.Directory);
            }).ToArray();
        }

        private static OregonResource[] ReadExecutable(string root, MemoryStream data)
        {
            var path = Path.Combine(root, "exe-index.json.gz");
            if (!File.Exists(path)) return [];
            var origin = checked((int)data.Length);
            using var input = File.OpenRead(path);
            using var index = new GZipStream(input, CompressionMode.Decompress);
            var entries = JsonSerializer.Deserialize<OregonResource[]>(index, JsonSerializerOptions.Web)!;
            using var payload = File.OpenRead(Path.Combine(root, "exe-resources.gz"));
            using var resources = new GZipStream(payload, CompressionMode.Decompress);
            resources.CopyTo(data);
            return entries.Select(row => row with
            {
                Start = checked(row.Start + origin),
                Image = row.Image is { } image ? image with { Pixels = checked(image.Pixels + origin) } : null
            }).ToArray();
        }

        private static OregonResource LooseWave(Recording r)
        {
            if (Path.GetFileName(r.Name) != r.Name || Path.GetExtension(r.Name) is not (".M" or ".S") ||
                r.Size is <= 44 or > 8_388_608 || r.Peaks.Length != 128 || r.Rate != 22050 || r.Channels is not (1 or 2))
                throw new InvalidDataException("Invalid Win95 recording entry.");
            var duration = TimeSpan.FromSeconds((double)r.Frames / r.Rate);
            var label = $"{duration:m\\:ss} · {(r.Channels == 1 ? "Mono" : "Stereo")}";
            return new OregonResource(r.Name, "LooseWav", JsonSerializer.SerializeToElement("WAVE"),
                JsonSerializer.SerializeToElement(r.Name), 0, r.Size, 0, true, null, label, r.Directory);
        }

        private async Task<byte[]> ReadRecordingAsync(OregonResource row, CancellationToken token)
        {
            var clip = _recordings[row.Id];
            var file = Path.Combine(_root, "loose", clip.Name + ".wav");
            if (new FileInfo(file).Length != clip.Size) throw new InvalidDataException("Recording length changed.");
            var bytes = await File.ReadAllBytesAsync(file, token);
            if (!Convert.ToHexString(SHA256.HashData(bytes)).Equals(clip.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The local recording differs from the review sample.");
            return bytes;
        }

        private static DecodedImage RecordingThumbnail(Recording clip, CancellationToken token)
        {
            const int width = 256, height = 144;
            var pixels = new byte[width * height * 4];
            for (var x = 0; x < width; x++)
            {
                token.ThrowIfCancellationRequested();
                int peak = Math.Max(1, clip.Peaks[x / 2] / 2);
                for (var y = 0; y < height; y++)
                {
                    var plot = Math.Abs(y - height / 2) <= peak;
                    var i = (y * width + x) * 4;
                    pixels[i] = plot ? (byte)124 : (byte)31;
                    pixels[i + 1] = plot ? (byte)203 : (byte)43;
                    pixels[i + 2] = plot ? (byte)217 : (byte)48;
                    pixels[i + 3] = 255;
                }
            }
            return new(width, height, pixels);
        }

        private void NavigateFolder(string? module)
        {
            _inside = module is not null;
            _module = module ?? Module;
            _kind = null;
            _results.FilterLabel = "Filter";
            _results.Search.Text = "";
            Filter();
        }
    }
}
