using Slfx77.Multitool.Core.Settings;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Tools;

/// <summary>Owns an isolated settings file and inert executable fixtures; none of the files are launched.</summary>
internal sealed class ExternalToolTestTree : IDisposable
{
    /// <summary>Gets this instance's fully qualified temporary ownership root.</summary>
    internal string Root { get; } = Path.GetFullPath(Path.Combine(Path.GetTempPath(),
        "multitool-tool-locator-" + Guid.NewGuid().ToString("N")));

    /// <summary>Gets a fresh store instance pointing at this test's isolated settings file.</summary>
    internal ExternalToolSettings Settings => new(Path.Combine(Root, "external-tools.json"));

    /// <summary>Removes only this instance's generated tree after verifying its temporary-root containment.</summary>
    public void Dispose()
    {
        var relative = Path.GetRelativePath(Path.GetFullPath(Path.GetTempPath()), Root);
        Assert.False(Path.IsPathRooted(relative));
        Assert.StartsWith("multitool-tool-locator-", relative, StringComparison.Ordinal);
        Assert.DoesNotContain(Path.DirectorySeparatorChar.ToString(), relative, StringComparison.Ordinal);
        Assert.DoesNotContain(Path.AltDirectorySeparatorChar.ToString(), relative, StringComparison.Ordinal);
        if (Directory.Exists(Root))
        {
            Directory.Delete(Root, true);
        }
    }

    /// <summary>Writes an inert candidate and grants Unix execute permission so discovery can inspect it.</summary>
    internal string CreateExecutable(string directory, string name = "tool.exe")
    {
        var parent = Directory.CreateDirectory(Path.Combine(Root, directory)).FullName;
        var path = Path.Combine(parent, name);
        File.WriteAllText(path, "Inert test fixture, deliberately not a valid executable.");
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        return path;
    }

    /// <summary>Creates a numeric or deliberately invalid resource directory beside a fixture.</summary>
    internal string CreateVersionDirectory(string executable, string version)
    {
        var relative = Path.GetRelativePath(Root, executable);
        Assert.False(Path.IsPathRooted(relative));
        Assert.False(relative == ".." ||
                     relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal));
        return Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(executable)!, version)).FullName;
    }
}
