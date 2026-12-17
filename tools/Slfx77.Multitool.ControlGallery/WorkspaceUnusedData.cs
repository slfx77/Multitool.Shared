// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Slfx77.Multitool.Core.Records;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>One unused or missing item: its table cells by column name and its details.</summary>
internal sealed record UnusedItem(string Name, string Kind, IReadOnlyDictionary<string, string> Cells, IReadOnlyList<RecordSection> Sections, bool OpensRecord);

/// <summary>One category of the results: its columns, its items, its kinds and what it shows before an item is selected.</summary>
internal sealed record UnusedCategory(int Total, string Hint, string[] Columns, IReadOnlyList<UnusedItem> Items, IReadOnlyList<RecordSection> Summary,
    string AllKinds, IReadOnlyList<string> Kinds);

/// <summary>Reads the concept's sample of an analysis.</summary>
internal sealed partial class WorkspaceUnusedData(JsonElement root)
{
    internal string Scope => Text(root.GetProperty("summary"), "scope");

    internal List<RecordTypeFamily> Families(bool counted)
    {
        int? Count(int count) => counted ? count : null;
        return
        [
            new("Named, not shipped", [new("missing", "Files", Count(Number(root.GetProperty("missing"), "files"))), new("missing-records", "Records", Count(0))]),
            new("Unused files",
            [
                .. root.GetProperty("files").EnumerateArray().Select(file => new RecordTypeItem("file:" + Text(file, "key"),
                    Text(file, "label") == "Voice" ? "Voice: cut lines" : Text(file, "label"), Count(Unused(file))))
            ]),
            new("Unused records",
            [
                .. root.GetProperty("families").EnumerateArray().Where(family => family.GetProperty("kinds").GetArrayLength() > 0).Select(family =>
                    new RecordTypeItem("family:" + Text(family, "key"), Text(family, "label"), Count(family.GetProperty("kinds").EnumerateArray().Sum(Unused))))
            ]),
            new("Not proven", [new("notproven", "Loaded by name", Count(Number(root.GetProperty("summary"), "notProven")))])
        ];
    }

    internal UnusedCategory Read(string id)
    {
        string key = id[(id.IndexOf(':', StringComparison.Ordinal) + 1)..];
        JsonElement Find(string list) => root.GetProperty(list).EnumerateArray().First(item => Text(item, "key") == key);
        return id == "missing" ? MissingFiles(root.GetProperty("missing"))
            : id == "file:voice" ? Voice(Find("files"), root.GetProperty("voice"))
            : id == "notproven" ? NotProven(root)
            : id.StartsWith("file:", StringComparison.Ordinal) ? Files(Find("files"))
            : id.StartsWith("family:", StringComparison.Ordinal) ? Records(Find("families"))
            : new UnusedCategory(0, "Find", ["File"], [], [], "All kinds", []);
    }

    private static UnusedCategory MissingFiles(JsonElement missing)
    {
        List<UnusedItem> items = [.. missing.GetProperty("samples").EnumerateArray().Select(sample =>
        {
            string path = Text(sample, "path"), by = Text(sample, "by"), also = sample.GetProperty("fo3").GetBoolean() ? "Yes" : "No";
            string file = Path.GetFileName(path), folder = Path.GetDirectoryName(path)!, uses = Shown(Number(sample, "refs")), namer = FormId().Replace(by, string.Empty);
            return new UnusedItem(file, Kind(path), new Dictionary<string, string>
            {
                ["File"] = file, ["Named by"] = namer, ["Uses"] = uses, ["In Fallout 3"] = also, ["Folder"] = folder
            },
            [
                new("File", [new("Folder", folder), new("Verdict", "Named, not shipped")]),
                new("Evidence", [new("Named by", namer) { LinkTarget = by }, new("Uses", uses), new("In the archives", "No"), new("In loose files", "No"), new("In Fallout 3", also)])
            ], OpensRecord: true);
        })];
        var shared = missing.GetProperty("groupsFo3");
        var groups = missing.GetProperty("groups").EnumerateObject().ToList();
        return new UnusedCategory(Number(missing, "files"), "Find in files named, not shipped", ["File", "Named by", "Uses", "In Fallout 3", "Folder"], items,
        [
            new("Kinds", [.. groups.Select(group => new RecordField(Title(group.Name),
                $"{Shown(group.Value.GetInt32())} · {Shown(shared.TryGetProperty(group.Name, out var also) ? also.GetInt32() : 0)} in Fallout 3"))]),
            new("Named by", [.. missing.GetProperty("by").EnumerateObject().Take(10).Select(by => new RecordField(by.Name, Shown(by.Value.GetInt32())))])
        ], "All kinds", [.. groups.Select(group => $"{Title(group.Name)} ({Shown(group.Value.GetInt32())})")]);
    }

    private static UnusedCategory Files(JsonElement file)
    {
        List<UnusedItem> items = [.. file.GetProperty("samples").EnumerateArray().Select(sample =>
        {
            string path = Text(sample, "path"), verdict = Text(sample, "verdict"), name = Path.GetFileName(path), folder = Path.GetDirectoryName(path)!;
            return new UnusedItem(name, verdict, new Dictionary<string, string> { ["File"] = name, ["Verdict"] = verdict, ["Folder"] = folder },
                [new("File", [new("Folder", folder), new("Verdict", verdict)])], OpensRecord: false);
        })];
        return new UnusedCategory(Unused(file), "Find in unused " + Text(file, "label").ToLowerInvariant(), ["File", "Verdict", "Folder"], items,
            [new("Files", [.. Verdicts(file)])], "All verdicts", [.. items.GroupBy(item => item.Kind).Select(group => $"{group.Key} ({Shown(group.Count())})")]);
    }

    private static UnusedCategory Voice(JsonElement file, JsonElement lines)
    {
        List<UnusedItem> items = [.. lines.EnumerateArray().Select(line =>
        {
            string name = Path.GetFileName(Text(line, "path")), voice = Text(line, "voice"), id = Text(line, "line");
            string size = string.Create(CultureInfo.CurrentCulture, $"{Math.Round(Number(line, "bytes") / 1024d):N0} KB");
            return new UnusedItem(name, voice, new Dictionary<string, string> { ["File"] = name, ["Voice type"] = voice, ["Line"] = id, ["Size"] = size },
            [
                new("File", [new("Voice type", voice), new("Archive", "Fallout - Voices1.bsa"), new("Size", size), new("Verdict", "Line missing")]),
                new("Evidence", [new("Quest", name.Split('_')[0].ToUpperInvariant()), new("Line", "0x" + id), new("In FalloutNV.esm", "No")])
            ], OpensRecord: false);
        })];
        return new UnusedCategory(Unused(file), "Find in voice: cut lines", ["File", "Voice type", "Line", "Size"], items,
            [new("Files", [.. Verdicts(file)])], "All voice types", [.. items.GroupBy(item => item.Kind).Select(group => $"{group.Key} ({Shown(group.Count())})")]);
    }

    private static UnusedCategory NotProven(JsonElement root)
    {
        const string prefix = "Not proven: ";
        List<UnusedItem> items = [.. root.GetProperty("files").EnumerateArray().SelectMany(file => file.GetProperty("verdicts").EnumerateObject()
            .Where(verdict => verdict.Name.StartsWith(prefix, StringComparison.Ordinal)).Select(verdict =>
            {
                string kind = Text(file, "label"), reason = verdict.Name[prefix.Length..], count = Shown(verdict.Value.GetInt32());
                return new UnusedItem(kind, kind, new Dictionary<string, string> { ["Kind"] = kind, ["Reason"] = reason, ["Files"] = count },
                    [new("Files", [new(kind, count), new("Reason", reason)])], OpensRecord: false);
            }))];
        return new UnusedCategory(items.Count, "Find in loaded by name", ["Kind", "Reason", "Files"], items,
            [new("Files", [.. items.Select(item => new RecordField(item.Kind, item.Cells["Files"]))])], "All kinds", []);
    }

    private static UnusedCategory Records(JsonElement family)
    {
        var kinds = family.GetProperty("kinds").EnumerateArray().ToDictionary(kind => Text(kind, "kind"));
        List<UnusedItem> items = [.. family.GetProperty("samples").EnumerateArray().Select(sample =>
        {
            string kind = Text(sample, "kind"), editor = Text(sample, "editor"), id = "0x" + Text(sample, "id"), verdict = Text(sample, "verdict");
            string name = kinds.TryGetValue(kind, out var known) ? Text(known, "name") : kind;
            return new UnusedItem(editor, name, new Dictionary<string, string> { ["Type"] = kind, ["Editor ID"] = editor, ["Form ID"] = id, ["Verdict"] = verdict },
            [
                new("Record", [new("Type", name), new("Form ID", id), new("Verdict", verdict)]),
                new("Evidence", verdict == "Unreferenced" ? [new("Named by", "Nothing"), new("Reserved by the game", "No")] : [new("Reached from the start", "No")])
            ], OpensRecord: true);
        })];
        return new UnusedCategory(kinds.Values.Sum(Unused), "Find in unused " + Text(family, "label").ToLowerInvariant(), ["Type", "Editor ID", "Form ID", "Verdict"], items,
            [.. kinds.Values.Select(kind => new RecordSection(Text(kind, "name"), [.. Verdicts(kind)]))], "All types",
            [.. kinds.Values.Select(kind => $"{Text(kind, "name")} ({Shown(Unused(kind))})")]);
    }

    private static IEnumerable<RecordField> Verdicts(JsonElement owner) =>
        owner.GetProperty("verdicts").EnumerateObject().Select(verdict => new RecordField(verdict.Name, Shown(verdict.Value.GetInt32())))
            .Append(new RecordField("Used", Shown(Number(owner, "used"))));

    private static int Unused(JsonElement owner) =>
        owner.GetProperty("verdicts").EnumerateObject().Where(verdict => !verdict.Name.StartsWith("Not proven", StringComparison.Ordinal)).Sum(verdict => verdict.Value.GetInt32());

    private static string Kind(string path) => path.Split('\\')[0].ToUpperInvariant() switch
    {
        "TEXTURES" => "Textures", "MESHES" => "Meshes", "MUSIC" => "Music", _ => "Sound"
    };

    private static string Title(string name) => char.ToUpperInvariant(name[0]) + name[1..];

    private static string Shown(int number) => number.ToString("N0", CultureInfo.CurrentCulture);

    private static string Text(JsonElement element, string name) => element.GetProperty(name).GetString()!;

    private static int Number(JsonElement element, string name) => element.GetProperty(name).GetInt32();

    [GeneratedRegex(@" [0-9A-Fa-f]{8}\b.*$")]
    private static partial Regex FormId();
}
