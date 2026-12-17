using System.Text.RegularExpressions;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     The NOTICE donor table pins the NMT donor digests at 83b7ec3d, and the moved sources carry the 0BSD SPDX line
///     (plan §1.3).
/// </summary>
public sealed class MediaBlenderNoticeTests
{
    /// <summary>
    ///     Donor digests computed independently with <c>git show 83b7ec3d:&lt;path&gt; | tr -d '\r' | sha256sum</c> on
    ///     2026-09-23.
    /// </summary>
    private static readonly (string DonorFileName, string Sha256)[] Donors =
    [
        ("import_package.py", "5bfb95d7db101610f506949e6c7e6b9f24e87bf36ce861fe3023447a8125ae50"),
        ("BlendBoneManifest.cs", "7959cb50bb13b70cd07708424e5555fd62eec6cd00a4cc40635b197d533bff66"),
        ("BlendMeshManifest.cs", "cac0fbed8299a6fb663503b91d447c3ae969ef76d27d4f11971d41361aea725b"),
        ("BlendNodeManifest.cs", "6b942c5235a7909dc3ad472b65062769332b4a7e8dc2deb3666efeaefd695e64"),
        ("BlendSkeletonManifest.cs", "e24ca2b4ff28fcc966bee9d1032c9e693890b2fc5d94082cc51712aa33ddb6dd"),
        ("BlendMorphChannelManifest.cs", "6bcd5f5022595272d7f0af94d44723a6348830db6b0bd5857c7f7ecbae43806e")
    ];

    /// <summary>Prefers the copied output notice, otherwise locates the source notice and asserts that it exists.</summary>
    private static string LocateNotice()
    {
        if (File.Exists(BlendTestPaths.OutputNotice))
        {
            return BlendTestPaths.OutputNotice;
        }

        var source = BlendTestPaths.BlenderSourceDirectory() is { } directory
            ? Path.Combine(directory, "NOTICE.md")
            : null;
        Assert.True(source is not null && File.Exists(source),
            "NOTICE.md was neither copied to notices/Slfx77.Multitool.Media.Blender/ in the build output nor found in the sources.");
        return source!;
    }

    /// <summary>Every donor row names its NMT path and the recorded LF-normalized digest, and the commit is cited.</summary>
    [Fact]
    public void DonorTableMatchesTheRecordedDigests()
    {
        var text = File.ReadAllText(LocateNotice());
        Assert.Contains("83b7ec3d", text, StringComparison.Ordinal);
        Assert.Contains("0BSD", text, StringComparison.Ordinal);
        var rows = text.Split('\n').Where(line => line.TrimStart().StartsWith('|')).ToList();
        foreach (var (donor, sha256) in Donors)
        {
            var matching = rows.Where(row => row.Contains(donor, StringComparison.Ordinal)).ToList();
            Assert.True(matching.Count > 0, $"No NOTICE table row names the donor {donor}.");
            Assert.Contains(matching, row => row.Contains(sha256, StringComparison.OrdinalIgnoreCase));
        }

        var digests = Regex.Matches(text, @"\b[0-9a-f]{64}\b", RegexOptions.IgnoreCase)
            .Select(match => match.Value.ToLowerInvariant()).Distinct().ToList();
        Assert.Equal(Donors.Select(donor => donor.Sha256).OrderBy(value => value, StringComparer.Ordinal),
            digests.OrderBy(value => value, StringComparer.Ordinal));
    }

    /// <summary>
    ///     The notice records that Blender is an unbundled external tool with a 5.0 minimum and that .blend output
    ///     belongs to the user.
    /// </summary>
    [Fact]
    public void NoticeStatesTheExternalToolAndOutputOwnership()
    {
        var text = File.ReadAllText(LocateNotice());
        Assert.Contains("5.0", text, StringComparison.Ordinal);
        Assert.Contains("belongs to the user", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("GPL-2.0-or-later",
            text.Replace("external", string.Empty, StringComparison.Ordinal).Split("Blender")[0],
            StringComparison.Ordinal);
    }

    /// <summary>Every C# source, importer module and the independent readback carry the 0BSD SPDX line.</summary>
    [Fact]
    public void MovedSourcesCarryTheSpdxHeader()
    {
        var directory = BlendTestPaths.BlenderSourceDirectory();
        Assert.SkipWhen(directory is null || !Directory.Exists(directory),
            "The Media.Blender sources are not reachable from this test host.");
        var sources = Directory.EnumerateFiles(directory!, "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar,
                               StringComparison.Ordinal)
                           && !file.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar,
                               StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(sources);
        Assert.All(sources,
            file => Assert.StartsWith("// SPDX-License-Identifier: 0BSD", File.ReadAllText(file),
                StringComparison.Ordinal));
        var python = Directory.EnumerateFiles(Path.Combine(directory!, "Python"), "*.py", SearchOption.AllDirectories)
            .Cast<string?>().Append(BlendTestPaths.ReadbackScript())
            .Where(path => path is not null && File.Exists(path)).ToList();
        Assert.NotEmpty(python);
        Assert.All(python,
            file => Assert.StartsWith("# SPDX-License-Identifier: 0BSD", File.ReadAllText(file!),
                StringComparison.Ordinal));
    }
}
