// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.Media.Images;
using static Slfx77.Multitool.ControlGallery.Worlds.AweReviewWorldSource;

namespace Slfx77.Multitool.ControlGallery.Worlds;

/// <summary>Export the retained scene art in room coordinates, independent of the map camera and overlays.</summary>
internal sealed class AweRoomExport(string directory, string source)
{
    internal enum Format { Png, Text, Json, Grids }
    internal sealed record Output(string Name, string? Input, Item? Scene = null);
    private sealed record Chapter(string Path, string Report);
    private sealed record ChapterIndex(Chapter[] Chapters);

    private readonly Item[] _rooms = Read<Item[]>(Path.Combine(directory, "catalog.json"))
        .Where(item => item.Source == source && item.Kind == "scene").ToArray();
    private readonly Dictionary<string, Room> _cache = new();

    internal Item? Find(string? id) => Array.Find(_rooms, item => item.Id == id);

    internal Room Model(Item item)
    {
        if (!_cache.TryGetValue(item.Id, out var model))
        {
            _cache[item.Id] = model = Read<Room>(Path.Combine(directory, item.Id, "scene.json"));
        }
        return model;
    }

    internal (List<Output> Files, int Skipped) Plan(Item item, bool all, Format format)
    {
        var files = new List<Output>();
        int skipped = 0;
        foreach (var entry in all ? _rooms : [item])
        {
            string stem = Path.ChangeExtension(entry.Path, null);
            var room = Model(entry);
            if (format == Format.Grids)
            {
                if (room.Grids.Length == 0)
                {
                    skipped++;
                }
                foreach (string path in room.Grids)
                {
                    var file = Path.GetFileName(path);
                    files.Add(new Output(stem + file[file.IndexOf('.')..], Path.Combine(entry.Id, path)));
                }
            }
            else if (format == Format.Png)
            {
                if (all && !room.Background && !room.Ordered(false).Any())
                {
                    skipped++;
                }
                else
                {
                    files.Add(new Output(stem + ".png", null, entry));
                }
            }
            else
            {
                string ext = format == Format.Text ? ".txt" : ".json";
                files.Add(new Output(stem + ext, Path.Combine(entry.Id, entry.Id + ext)));
            }
        }
        if (all && source == "lights")
        {
            foreach (var chapter in Read<ChapterIndex>(Path.Combine(directory, "chapters.json")).Chapters)
            {
                files.Add(new Output(chapter.Path + ".txt", chapter.Report));
            }
        }
        return (files, skipped);
    }

    internal Task<byte[]> RenderAsync(Output output, bool reverse, IReadOnlySet<string>? visible, CancellationToken token)
    {
        if (output.Scene is not { } entry)
        {
            return File.ReadAllBytesAsync(Path.Combine(directory, output.Input!), token);
        }
        var model = Model(entry);
        return Task.Run(() =>
        {
            var pixels = new byte[checked(model.Width * model.Height * 4)];
            void Paint(string file, int left, int top)
            {
                using var input = File.OpenRead(Path.Combine(directory, entry.Id, file));
                var art = ImageFrameDecoder.Decode(input, 4096 * 4096, 4096, token);
                var rgba = art.Pixels.Span;
                for (int y = Math.Max(0, -top); y < Math.Min(art.Height, model.Height - top); y++)
                {
                    token.ThrowIfCancellationRequested();
                    for (int x = Math.Max(0, -left); x < Math.Min(art.Width, model.Width - left); x++)
                    {
                        int s = (y * art.Width + x) * 4;
                        int t = ((y + top) * model.Width + x + left) * 4;
                        int a = rgba[s + 3];
                        if (a == 0)
                        {
                            continue;
                        }
                        if (a == 255)
                        {
                            rgba.Slice(s, 4).CopyTo(pixels.AsSpan(t));
                            continue;
                        }
                        int old = pixels[t + 3] * (255 - a);
                        int alpha = a + old / 255;
                        for (int c = 0; c < 3; c++)
                        {
                            pixels[t + c] = (byte)((rgba[s + c] * a + pixels[t + c] * old / 255) / alpha);
                        }
                        pixels[t + 3] = (byte)alpha;
                    }
                }
            }
            if (model.Background && (visible?.Contains("background") ?? true))
            {
                Paint("background.png", 0, 0);
            }
            foreach (var body in model.Ordered(reverse))
            {
                if (visible?.Contains("body-" + body.Offset) ?? true)
                {
                    Paint(body.Image!, body.X, body.Y);
                }
            }
            return PngExporter.WritePngToMemory(model.Width, model.Height, pixels);
        }, token);
    }
}
