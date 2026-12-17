// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace Slfx77.Multitool.ControlGallery;

// Only the indexed DDS ranges are exportable. The mixed review file also contains
// preview-only regions, which must never become part of a saved dump or a ZIP.
internal static class DumpBatch
{
    internal sealed record Texture(string Name, int Offset, int Length, string Sha256);
    internal sealed record Dump(string Name, string Source, int Size, string Sha256, string? Report,
        int ReportCount, Texture[] Textures)
    {
        internal string DirectoryName => Path.GetFileNameWithoutExtension(Name);
    }

    internal sealed record Folder(string Name, int[] Files);
    internal sealed record Catalog(Dump[] Files, Folder[] Folders);
    internal sealed record Report(string Name, string Path, string Sha256, int Size);
    internal sealed record Output(string Name, ReadOnlyMemory<byte> Data);
    internal sealed record Plan(bool Dds, bool Reports, bool Verbose, bool Compare, bool SkipExisting, int Threads);
    internal sealed record Outcome(Dump File, string Status, string? Error = null);

    private static void Verify(ReadOnlySpan<byte> data, string expected)
    {
        if (Convert.ToHexStringLower(SHA256.HashData(data)) != expected)
        {
            throw new InvalidDataException("The sample checksum changed.");
        }
    }

    private static Output Text(string name, string content) => new(name, Encoding.UTF8.GetBytes(content));

    internal static async Task<List<Output>> PrepareAsync(string root, Dump dump, Plan plan,
        Dictionary<string, Report[]> reports, CancellationToken token)
    {
        var raw = new byte[dump.Size];
        await using (var input = File.OpenRead(Path.Combine(root, "bethesda-files", dump.Source)))
        {
            await input.ReadExactlyAsync(raw, token);
        }
        Verify(raw, dump.Sha256);
        var outputs = new List<Output>();
        var csv = new StringBuilder("File,Offset,Bytes\n");
        foreach (var texture in dump.Textures)
        {
            if (!texture.Name.EndsWith(".dds", StringComparison.OrdinalIgnoreCase) ||
                texture.Offset < 0 || texture.Length < 4 || texture.Offset > raw.Length - texture.Length)
            {
                throw new InvalidDataException("Incomplete texture data.");
            }
            var bytes = raw.AsMemory(texture.Offset, texture.Length);
            Verify(bytes.Span, texture.Sha256);
            if (!plan.Dds)
            {
                continue;
            }
            outputs.Add(new Output(texture.Name, bytes));
            csv.Append(FormattableString.Invariant($"{texture.Name},{texture.Offset},{texture.Length}\n"));
        }
        if (plan.Reports)
        {
            outputs.Add(Text("extraction.csv", csv.ToString()));
            if (dump.Report is { } scope)
            {
                if (!reports.TryGetValue(scope, out var list) || list.Length != dump.ReportCount)
                {
                    throw new InvalidDataException("The report list is incomplete.");
                }
                foreach (var item in list)
                {
                    await using var packed = File.OpenRead(Path.Combine(root, "reports", item.Path));
                    await using var reader = new GZipStream(packed, CompressionMode.Decompress);
                    var bytes = new byte[item.Size];
                    await reader.ReadExactlyAsync(bytes, token);
                    if (reader.ReadByte() != -1)
                    {
                        throw new InvalidDataException("Unexpected report length.");
                    }
                    Verify(bytes, item.Sha256);
                    outputs.Add(new Output("reports/" + item.Name, bytes));
                }
            }
        }
        if (plan.Verbose)
        {
            outputs.Add(Text("log.txt", dump.Name + "\n" + (plan.Dds ? csv.ToString() : "DDS excluded by filter\n")));
        }
        return outputs;
    }

    // Comparison uses the selected source order, independent of table sorting, worker
    // completion order and whether the destination already had a dump directory.
    internal static Output[] Compare(IEnumerable<Outcome> results, bool includeDds)
    {
        var files = results.Where(r => r.Error is null).Select(r => r.File).ToArray();
        if (files.Length < 2)
        {
            return [];
        }
        var csv = new StringBuilder("Dump,Texture,SHA256\n");
        var html = new StringBuilder("<!doctype html><meta charset=utf-8><title>Dump comparison</title>" +
            "<style>body{font:15px system-ui;margin:2rem}th,td{padding:.5rem 1rem;text-align:left;border-bottom:1px solid #888}</style>" +
            "<h1>Dump comparison</h1><p>Review textures matched by SHA-256</p><table><tr><th>Texture</th>");
        foreach (var file in files)
        {
            html.Append(CultureInfo.InvariantCulture, $"<th>{WebUtility.HtmlEncode(file.Name)}</th>");
            if (!includeDds)
            {
                csv.Append(CultureInfo.InvariantCulture, $"{file.Name},,\n");
            }
            else
            {
                foreach (var item in file.Textures)
                {
                    csv.Append(CultureInfo.InvariantCulture, $"{file.Name},{item.Name},{item.Sha256}\n");
                }
            }
        }
        html.Append("</tr>");
        if (includeDds)
        {
            foreach (var item in files.SelectMany(f => f.Textures).DistinctBy(t => t.Sha256))
            {
                html.Append(CultureInfo.InvariantCulture, $"<tr><th>{WebUtility.HtmlEncode(item.Name)}</th>");
                foreach (var file in files)
                {
                    html.Append(file.Textures.Any(t => t.Sha256 == item.Sha256) ? "<td>Present</td>" : "<td>Absent</td>");
                }
                html.Append("</tr>");
            }
        }
        html.Append("</table>");
        if (!includeDds)
        {
            html.Append("<p>DDS excluded by filter.</p>");
        }
        return [Text("comparison.csv", csv.ToString()), Text("comparison/index.html", html.ToString())];
    }

    internal static async Task<Outcome[]> RunAsync(Dump[] files, Plan plan,
        Func<Dump, bool> exists, Func<Dump, CancellationToken, Task> extract,
        Action<Dump, string> changed, CancellationToken token)
    {
        using var slots = new SemaphoreSlim(plan.Threads);
        async Task<Outcome> Process(Dump file)
        {
            await slots.WaitAsync(token);
            try
            {
                if (plan.SkipExisting && exists(file))
                {
                    return Finish("Skipped");
                }
                changed(file, plan.Reports ? "Analyzing…" : "Extracting…");
                await extract(file, token);
                return Finish("Complete");
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
            catch (Exception error) { return Finish("Failed", error.Message); }
            finally { slots.Release(); }

            Outcome Finish(string status, string? error = null)
            {
                changed(file, error is null ? status : "Failed · " + error);
                return new Outcome(file, status, error);
            }
        }

        return await Task.WhenAll(files.Select(Process));
    }
}
