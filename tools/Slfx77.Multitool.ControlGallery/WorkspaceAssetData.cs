// SPDX-License-Identifier: 0BSD
using System.Text.Json;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Images;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>One Files page of a tool as the concept shows it: the tree, the open folder's first files, and the open file.</summary>
internal sealed class WorkspaceAssetData
{
    private readonly Dictionary<string, Node> _containers = new(StringComparer.Ordinal);
    private DecodedImage? _sheet;

    internal Node Root { get; private set; } = null!;
    internal Node Level { get; private set; } = null!;

    /// <summary>The steps from the root to the open folder.</summary>
    internal IReadOnlyList<Node> Path { get; private set; } = [];
    internal IReadOnlyList<Node> Files { get; private set; } = [];
    internal IReadOnlyList<Node> Checked { get; private set; } = [];
    internal IReadOnlyList<Place> Shortcuts { get; private set; } = [];
    internal Node? Focus { get; private set; }

    /// <summary>What a type tab is narrowed to, or empty.</summary>
    internal string Scope { get; private set; } = string.Empty;

    /// <summary>The line under the tree that counts what was opened.</summary>
    internal string Total { get; private set; } = string.Empty;
    internal string Items { get; private set; } = string.Empty;
    internal string Selected { get; private set; } = string.Empty;

    /// <summary>Whether Recursive is on, or null where the folder has no folders.</summary>
    internal bool? Recursive { get; private set; }
    internal JsonElement Preview { get; private set; }

    /// <summary>The open file's properties.</summary>
    internal (string, string)[] Facts { get; private set; } = [];

    /// <summary>The open file's picture in full, or a picture of its model.</summary>
    internal string? Picture { get; private set; }

    /// <summary>A folder or container above the tiles.</summary>
    internal sealed record Place(string Name, bool IsContainer);

    /// <summary>A folder, an archive that opens like one, or a file.</summary>
    internal sealed class Node(string path, string name, string kind, Node? parent)
    {
        internal string Path { get; } = path;
        internal string Name { get; } = name;
        internal string Kind { get; } = kind;
        internal long? Size { get; init; }
        internal Node? Parent { get; } = parent;
        internal List<Node> Children { get; } = [];
        internal string Caption { get; init; } = string.Empty;
        internal bool IsFolder => Kind == "Folder";
        internal bool IsLevel => IsFolder || Holds;
        internal bool Holds { get; init; }
        internal bool HasLevels { get; init; }

        /// <summary>The rectangle of its picture on the sheet, or null without one.</summary>
        internal int[]? Cell { get; init; }

        internal string SizeText => Size switch
        {
            null => string.Empty,
            < 1024 => $"{Size:N0} bytes",
            < 1048576 => $"{Size / 1024.0:N1} KB",
            _ => $"{Size / 1048576.0:N1} MB"
        };
    }

    /// <summary>Reads one page.</summary>
    /// <param name="site">The concept's folder.</param>
    /// <param name="tool">nv, t2, jimmy or ot.</param>
    /// <param name="tab">files, models, textures or audio.</param>
    internal static async Task<WorkspaceAssetData> LoadAsync(string site, string tool, string tab)
    {
        string folder = System.IO.Path.Combine(site, "..", "native-pictures");
        await using var stream = File.OpenRead(System.IO.Path.Combine(folder, $"assets-{tool}-{tab}.json"));
        using var json = await JsonDocument.ParseAsync(stream);
        var page = json.RootElement;
        var data = new WorkspaceAssetData
        {
            Scope = Text(page, "scope"), Items = Text(page, "count"), Selected = Text(page, "selected"), Preview = page.GetProperty("preview").Clone(),
            Facts = [.. page.GetProperty("facts").EnumerateArray().Select(static fact => (fact[0].GetString()!, fact[1].GetString()!))],
            Recursive = page.GetProperty("recursive").GetInt32() switch { -1 => null, 0 => false, _ => true },
            Total = page.GetProperty("meta").EnumerateArray().Select(static line => line.GetString()!).Skip(1).FirstOrDefault() ?? string.Empty,
            Shortcuts = [.. page.GetProperty("chips").EnumerateArray().Select(static chip => new Place(Text(chip, "name"), chip.GetProperty("archive").GetBoolean()))]
        };
        data.ReadTree(page);
        if (Text(page, "sheet") is { Length: > 0 } sheet) data._sheet = await DecodeAsync(System.IO.Path.Combine(folder, sheet));
        if (Text(data.Preview, "picture") is { Length: > 0 } picture) data.Picture = System.IO.Path.GetFullPath(System.IO.Path.Combine(folder, picture));
        return data;
    }

    /// <summary>The picture of a file, cut from the sheet.</summary>
    internal DecodedImage Cut(Node node)
    {
        int x = node.Cell![1], y = node.Cell[2], width = node.Cell[3], height = node.Cell[4];
        byte[] pixels = new byte[width * height * 4];
        for (int row = 0; row < height; row++)
            _sheet!.Pixels.Span.Slice(((y + row) * _sheet.Width + x) * 4, width * 4).CopyTo(pixels.AsSpan(row * width * 4));
        return new DecodedImage(width, height, pixels);
    }

    internal static Task<DecodedImage> DecodeAsync(string path) => Task.Run(() =>
    {
        using var input = File.OpenRead(path);
        return ImageThumbnailDecoder.Decode(input, 4096 * 4096, 4096, CancellationToken.None);
    });

    /// <summary>A text value, empty when it is missing or null.</summary>
    internal static string Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : string.Empty;

    private void ReadTree(JsonElement page)
    {
        var paths = new HashSet<string>(StringComparer.Ordinal);
        var chosen = new List<Node>();
        var mixed = new List<Node>();
        var open = new List<Node>();
        foreach (var row in page.GetProperty("tree").EnumerateArray())
        {
            int depth = row.GetProperty("depth").GetInt32();
            open.RemoveRange(depth, open.Count - depth);
            var parent = open.LastOrDefault();
            string name = Text(row, "name");
            bool archive = row.GetProperty("archive").GetBoolean();
            var node = new Node(parent is null or { Parent: null } ? name : parent.Path + "/" + name, name, archive ? "Archive" : "Folder", parent)
            {
                Holds = archive, HasLevels = row.GetProperty("more").GetBoolean()
            };
            Root ??= node;
            parent?.Children.Add(node);
            open.Add(node);
            if (row.GetProperty("here").GetBoolean()) (Level, Path) = (node, [.. open]);
            Note(node, row.GetProperty("state").GetInt32());
        }
        Level ??= Root;
        if (Path.Count == 0) Path = [Root];
        foreach (var child in Level.Children) _containers[child.Name] = child;
        var files = new List<Node>();
        foreach (var row in page.GetProperty("rows").EnumerateArray())
        {
            string name = Text(row, "name");
            if (!_containers.TryGetValue(name, out var listed))
            {
                string path = Text(row, "path");
                for (int copy = 2; !paths.Add(path); copy++) path = $"{Text(row, "path")} ({copy})";
                listed = Read(row, name, Level, path);
                Level.Children.Add(listed);
                if (row.GetProperty("state").GetInt32() == 1) chosen.Add(listed);
                files.Add(listed);
            }
            else
            {
                // The tile of a container carries its size and caption; its check is the tree's.
                files.Add(listed);
                _captions[listed] = Read(row, name, Level, listed.Path);
            }
            if (row.GetProperty("focus").GetBoolean()) Focus = listed;
        }
        // A partly checked place holds a checked file the page doesn't list, and one that isn't checked.
        foreach (var node in mixed.Where(node => !Holds(node, chosen)))
        {
            chosen.Add(Hidden(node, 0));
            Hidden(node, 1);
        }
        (Files, Checked) = (files, chosen);

        void Note(Node node, int state)
        {
            if (state == 2) mixed.Add(node);
            else if (state == 1 && (node.Parent is null || !chosen.Contains(node.Parent))) chosen.Add(node);
        }
    }

    private readonly Dictionary<Node, Node> _captions = [];

    /// <summary>What the tile of a file shows: for a container its own row, which the tree doesn't have.</summary>
    internal Node Shown(Node node) => _captions.GetValueOrDefault(node, node);

    private static Node Read(JsonElement row, string name, Node parent, string path) => new(path, name, Text(row, "kind"), parent)
    {
        Size = row.GetProperty("size").ValueKind == JsonValueKind.Number ? row.GetProperty("size").GetInt64() : null, Caption = Text(row, "caption"),
        Holds = row.GetProperty("container").GetBoolean(),
        Cell = row.GetProperty("cell").ValueKind == JsonValueKind.Array ? [.. row.GetProperty("cell").EnumerateArray().Select(static value => value.GetInt32())] : null
    };

    private static bool Holds(Node node, List<Node> chosen) => node.Children.Exists(child => chosen.Contains(child) || Holds(child, chosen)) && node.Children.Count > 1;

    private static Node Hidden(Node parent, int number)
    {
        var node = new Node($"{parent.Path}#{number}", $"#{number}", "File", parent);
        parent.Children.Add(node);
        return node;
    }
}
