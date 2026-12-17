// SPDX-License-Identifier: 0BSD
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record RepackIndex(string Sha256, int Length, RepackBuild[] Sources, string Profile,
        string[] Overrides, string[] Absent);

    private sealed record RepackBuild(string Title, string Ini, RepackMember[] Menus, RepackBsa[] Archives);

    private sealed record RepackBsa(string Name, int Count, int Xma, int Ddx, int Models);

    private sealed record RepackMember(string Path, int Start, int Length);

    private sealed record RepackFile(string Path, string Kind, RepackMember? Member = null, byte[]? Content = null);

    // The review samples have a single [Archive] SArchiveList and one Xbox intro movie.
    // IniProcessor uses every source BSA, even when the user only repacks a subset.
    private static string ReviewIni(string original, string[] archives, bool convert)
    {
        string ConvertLine(string line)
        {
            int eq = line.IndexOf('=');
            if (eq < 0 || line.TrimStart().StartsWith(';')) { return line; }
            string key = line[..eq].Trim();
            string value = line[(eq + 1)..];
            if (key.Equals("SArchiveList", StringComparison.OrdinalIgnoreCase))
            {
                var names = value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                if (convert && !value.Contains("Voices2", StringComparison.OrdinalIgnoreCase))
                {
                    for (int i = 2; i <= 4; i++) { names.Add($"Fallout - Voices{i}.bsa"); }
                }
                names.UnionWith(archives);
                return key + "=" + string.Join(", ", names.Order(StringComparer.OrdinalIgnoreCase));
            }
            if (!convert) { return line; }
            if (key.Equals("sIntroMovie", StringComparison.OrdinalIgnoreCase) && value.Contains("Vsk", StringComparison.OrdinalIgnoreCase))
            {
                return key + "=FNV_FE_Intro.bik";
            }
            if (key.Equals("bUseMyGamesDirectory", StringComparison.OrdinalIgnoreCase)) { return key + "=1"; }
            string result = Regex.Replace(value, @"\.ddx\b", ".dds", RegexOptions.IgnoreCase);
            result = Regex.Replace(result, @"\.xma\b", value.Contains("Music", StringComparison.OrdinalIgnoreCase) ? ".mp3" : ".wav",
                RegexOptions.IgnoreCase);
            return result == value ? line : $"{key}={result}";
        }
        var text = new StringBuilder();
        foreach (var line in original.Split('\n')) { text.Append(ConvertLine(line.TrimEnd('\r'))).Append("\r\n"); }
        // The default goes through both conversion and archive-list normalization.
        if (convert) { text.Append("\r\n"); }
        return text.ToString();
    }

    private static List<RepackFile> RepackFiles(RepackIndex index, RepackBuild build, BethesdaPack pc,
        bool includeMenus, bool usePc, bool ini, bool profile)
    {
        var files = new List<RepackFile>();
        var overrides = index.Overrides.ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (includeMenus)
        {
            var written = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (usePc)
            {
                foreach (var item in pc.Files)
                {
                    if (!item.Path.StartsWith("menus/", StringComparison.OrdinalIgnoreCase) ||
                        item.Path.Equals("menus/falloutdict.txt", StringComparison.OrdinalIgnoreCase)) { continue; }
                    bool replace = overrides.Contains(item.Path);
                    if (!replace && build.Menus.Any(m => m.Path.Equals(item.Path, StringComparison.OrdinalIgnoreCase))) { continue; }
                    if (written.Add(item.Path))
                    {
                        files.Add(new RepackFile("Data/" + item.Path, replace ? "PC replacement" : "PC addition",
                            new RepackMember(item.Path, item.Start, item.Length)));
                    }
                }
            }
            foreach (var item in build.Menus)
            {
                if (written.Add(item.Path))
                {
                    files.Add(new RepackFile("Data/" + item.Path,
                        overrides.Contains(item.Path) ? "Xbox fallback" : "Xbox", item));
                }
            }
        }
        if (ini)
        {
            var archives = build.Archives.Select(a => a.Name).ToArray();
            byte[] Convert(string source, bool game) =>
                Encoding.UTF8.GetBytes("\uFEFF" + ReviewIni(source, archives, game));
            files.Add(new RepackFile("Fallout_default.ini", "PC settings", Content: Convert(build.Ini, true)));
            if (profile)
            {
                files.Add(new RepackFile("Profile sample/Fallout.ini.backup", "Backup", Content: Encoding.UTF8.GetBytes(index.Profile)));
                files.Add(new RepackFile("Profile sample/Fallout.ini", "Profile sample", Content: Convert(index.Profile, false)));
            }
        }
        return files;
    }

    private async Task SaveRepackOutputAsync(RepackIndex index, ReviewPack<BethesdaPack> pc,
        List<RepackFile> files, bool single, IProgress<string> progress, CancellationToken token)
    {
        string name = single ? Path.GetFileName(files.Single().Path) : "New Vegas - menus and settings.zip";
        string? output = await _picker.PickSaveFileAsync(name, single ? "Review file" : "Review ZIP", [Path.GetExtension(name)], token);
        token.ThrowIfCancellationRequested();
        if (output is null) { throw new OperationCanceledException(); }
        progress.Report("Checking menu sources…");
        byte[] xbox = files.Any(f => f.Kind.StartsWith("Xbox", StringComparison.Ordinal))
            ? await LoadReviewPackAsync("bethesda-repack", new ReviewPack<RepackBuild>(index.Sha256, index.Length, index.Sources)) : [];
        token.ThrowIfCancellationRequested();
        byte[] donor = files.Any(f => f.Member != null && f.Kind.StartsWith("PC", StringComparison.Ordinal))
            ? await LoadReviewPackAsync("bethesda-archives", pc) : [];
        token.ThrowIfCancellationRequested();
        ReadOnlyMemory<byte> Bytes(RepackFile file)
        {
            if (file.Member is not { } member) { return file.Content!; }
            var data = file.Kind.StartsWith("PC", StringComparison.Ordinal) ? donor : xbox;
            return data.AsMemory(member.Start, member.Length);
        }
        if (single)
        {
            await SaveOriginalAsync(Path.GetDirectoryName(output)!, Path.GetFileName(output), Bytes(files.Single()), true, token);
            return;
        }
        var bytes = await Task.Run(() =>
        {
            using var result = new MemoryStream();
            using (var zip = new ZipArchive(result, ZipArchiveMode.Create, leaveOpen: true))
            {
                int count = 0;
                foreach (var file in files)
                {
                    token.ThrowIfCancellationRequested();
                    progress.Report($"{++count}/{files.Count} · {file.Path}");
                    if (file.Path.Contains('\\') || file.Path.Contains(':') ||
                        file.Path.Split('/').Any(segment => segment is "" or "." or ".."))
                    {
                        throw new InvalidDataException("Invalid sample output path.");
                    }
                    using var entry = zip.CreateEntry(file.Path, CompressionLevel.Fastest).Open();
                    entry.Write(Bytes(file).Span);
                }
            }
            return result.ToArray();
        }, token);
        token.ThrowIfCancellationRequested();
        await SaveOriginalAsync(Path.GetDirectoryName(output)!, Path.GetFileName(output), bytes, true, token);
    }
}
