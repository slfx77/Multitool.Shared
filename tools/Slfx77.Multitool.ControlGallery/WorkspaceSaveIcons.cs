// SPDX-License-Identifier: 0BSD
using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.MemoryCards;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The concept's invented save icons, written as the files a card holds so that the card reader reads them.</summary>
internal sealed class WorkspaceSaveIcons
{
    private readonly JsonElement _icons;
    private readonly Dictionary<string, DecodedImage> _pictures;

    private WorkspaceSaveIcons(JsonElement icons, Dictionary<string, DecodedImage> pictures) => (_icons, _pictures) = (icons, pictures);

    internal static async Task<WorkspaceSaveIcons> ReadAsync(string site)
    {
        string folder = Path.Combine(site, "saves");
        using var icons = JsonDocument.Parse(await File.ReadAllBytesAsync(Path.Combine(folder, "icons.json")));
        using var packed = JsonDocument.Parse(await File.ReadAllBytesAsync(Path.Combine(folder, "icon-pictures.json")));
        Dictionary<string, DecodedImage> pictures = [];
        foreach (var picture in packed.RootElement.EnumerateObject())
        {
            string text = picture.Value.GetString()!;
            using var stream = new MemoryStream(Convert.FromBase64String(text[(text.IndexOf(',') + 1)..]));
            pictures[picture.Name] = ImageThumbnailDecoder.Decode(stream, 4096 * 4096, 4096, CancellationToken.None);
        }
        return new WorkspaceSaveIcons(icons.RootElement.Clone(), pictures);
    }

    /// <summary>Reads a save's icon, or null when it has none.</summary>
    /// <param name="save">The save's entry in the concept's list.</param>
    internal MemoryCardIcon? Icon(JsonElement save)
    {
        string folder = save.GetProperty("folder").GetString()!;
        if (Pictures(folder) is { Count: > 0 } pictures) return new MemoryCardIcon([], null, pictures);
        if (!save.TryGetProperty("icons", out var icons) || icons.ValueKind != JsonValueKind.Object) return null;
        (string Name, Ps2IconUses Use)[] uses = [("list", Ps2IconUses.List), ("copy", Ps2IconUses.Copy), ("delete", Ps2IconUses.Delete)];
        return new MemoryCardIcon([.. uses.GroupBy(use => icons.GetProperty(use.Name).GetString()!, static use => use.Use)
            .Select(file => new Ps2IconFile(file.Key, file.Aggregate(static (all, use) => all | use), Model(file.Key)))], Scene(folder), []);
    }

    /// <summary>Reads a PlayStation 2 icon by its file name.</summary>
    private Ps2IconModel Model(string file)
    {
        var icon = _icons.GetProperty("models").GetProperty(file);
        var shapes = icon.GetProperty("shapes").EnumerateArray().Select(Numbers).ToArray();
        float[] normals = Numbers(icon.GetProperty("normals")), places = Numbers(icon.GetProperty("uv")), colors = Numbers(icon.GetProperty("colors"));
        int vertices = icon.GetProperty("vertices").GetInt32();
        using var bytes = new MemoryStream();
        using var writer = new BinaryWriter(bytes);
        writer.Write(0x010000);
        writer.Write(shapes.Length);
        writer.Write(7);
        writer.Write(1f);
        writer.Write(vertices);
        for (int vertex = 0; vertex < vertices; vertex++)
        {
            foreach (float[] shape in shapes) Row(shape.AsSpan(vertex * 3, 3));
            Row(normals.AsSpan(vertex * 3, 3));
            writer.Write(Fixed(places[vertex * 2]));
            writer.Write(Fixed(places[vertex * 2 + 1]));
            for (int part = 0; part < 3; part++) writer.Write((byte)Math.Round(colors[vertex * 3 + part] * 128));
            writer.Write((byte)128);
        }
        var animation = icon.GetProperty("animation");
        var tracks = animation.GetProperty("tracks");
        writer.Write(1);
        writer.Write(animation.GetProperty("length").GetInt32());
        writer.Write(animation.GetProperty("speed").GetSingle());
        writer.Write(animation.GetProperty("offset").GetInt32());
        writer.Write(tracks.GetArrayLength());
        foreach (var track in tracks.EnumerateArray())
        {
            var keys = track.GetProperty("keys");
            writer.Write(track.GetProperty("shape").GetInt32());
            writer.Write(keys.GetArrayLength());
            foreach (var key in keys.EnumerateArray())
                foreach (float part in Numbers(key)) writer.Write(part);
        }
        var pixels = _pictures[icon.GetProperty("texture").GetProperty("file").GetString()!].Pixels.Span;
        for (int at = 0; at < pixels.Length; at += 4)
            writer.Write((ushort)(pixels[at] >> 3 | pixels[at + 1] >> 3 << 5 | pixels[at + 2] >> 3 << 10 | 0x8000));
        return Ps2IconModel.TryRead(bytes.ToArray()) ?? throw new InvalidDataException(file + " is not a save icon.");

        void Row(ReadOnlySpan<float> values)
        {
            foreach (float value in values) writer.Write(Fixed(value));
            writer.Write((short)0);
        }
    }

    /// <summary>Reads the background and lights of a save, or null when it has none.</summary>
    private Ps2IconScene? Scene(string save)
    {
        if (!_icons.GetProperty("scenes").TryGetProperty(save, out var scene)) return null;
        using var bytes = new MemoryStream(new byte[0xC0]);
        using var writer = new BinaryWriter(bytes);
        writer.Write("PS2D"u8);
        bytes.Position = 0x0C;
        writer.Write(Part(scene.GetProperty("opacity").GetSingle()));
        foreach (var corner in scene.GetProperty("corners").EnumerateArray())
        {
            foreach (float part in Numbers(corner)) writer.Write(Part(part));
            writer.Write(0);
        }
        foreach (var row in scene.GetProperty("lightDirections").EnumerateArray().Concat(scene.GetProperty("lightColors").EnumerateArray()).Append(scene.GetProperty("ambient")))
        {
            foreach (float part in Numbers(row)) writer.Write(part);
            writer.Write(0f);
        }
        return Ps2IconScene.TryRead(bytes.ToArray()) ?? throw new InvalidDataException(save + " has no icon.sys.");
    }

    /// <summary>Cuts the pictures of a PlayStation save out of their strip; a save without an icon has none.</summary>
    private IReadOnlyList<DecodedImage> Pictures(string save)
    {
        if (!_icons.GetProperty("pictures").TryGetProperty(save, out var info)) return [];
        var strip = _pictures[info.GetProperty("file").GetString()!];
        int width = info.GetProperty("width").GetInt32(), height = info.GetProperty("height").GetInt32();
        return [.. Enumerable.Range(0, info.GetProperty("frames").GetInt32()).Select(frame =>
        {
            byte[] pixels = new byte[width * height * 4];
            for (int y = 0; y < height; y++)
                strip.Pixels.Span.Slice((y * strip.Width + frame * width) * 4, width * 4).CopyTo(pixels.AsSpan(y * width * 4));
            return new DecodedImage(width, height, pixels);
        })];
    }

    private static float[] Numbers(JsonElement list) => [.. list.EnumerateArray().Select(static value => value.GetSingle())];

    private static short Fixed(float value) => (short)Math.Clamp(Math.Round(value * 4096), short.MinValue, short.MaxValue);

    private static uint Part(float value) => (uint)Math.Round(value * 128);
}
