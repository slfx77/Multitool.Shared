using System.Diagnostics;
using Slfx77.Multitool.Core.Settings;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     Owns an isolated external-tool settings file, an output directory and inert executable fixtures; nothing here
///     is launched.
/// </summary>
/// <remarks>Mirrors the Media.Tests ExternalToolTestTree so no default-suite run reads the developer's per-user store.</remarks>
internal sealed class BlendTestTree : IDisposable
{
    private const string Prefix = "multitool-blender-tests-";

    /// <summary>Gets this instance's fully qualified temporary ownership root.</summary>
    internal string Root { get; } =
        Path.GetFullPath(Path.Combine(Path.GetTempPath(), Prefix + Guid.NewGuid().ToString("N")));

    /// <summary>Gets the isolated settings file that every writer in this test reads.</summary>
    internal string StoragePath => Path.Combine(Root, "external-tools.json");

    /// <summary>Gets a fresh store instance pointing at this test's isolated settings file.</summary>
    internal ExternalToolSettings Settings => new(StoragePath);

    /// <summary>Gets an existing empty directory that receives outputs and staged files.</summary>
    internal string OutputDirectory => Directory.CreateDirectory(Path.Combine(Root, "output")).FullName;

    /// <summary>Removes only this instance's generated tree after verifying its temporary-root containment.</summary>
    public void Dispose()
    {
        var relative = Path.GetRelativePath(Path.GetFullPath(Path.GetTempPath()), Root);
        Assert.False(Path.IsPathRooted(relative));
        Assert.StartsWith(Prefix, relative, StringComparison.Ordinal);
        Assert.DoesNotContain(Path.DirectorySeparatorChar.ToString(), relative, StringComparison.Ordinal);
        Assert.DoesNotContain(Path.AltDirectorySeparatorChar.ToString(), relative, StringComparison.Ordinal);
        if (Directory.Exists(Root))
        {
            Directory.Delete(Root, true);
        }
    }

    /// <summary>Writes an inert candidate and grants Unix execute permission so discovery can inspect it.</summary>
    /// <param name="directory">A directory name below the root.</param>
    /// <param name="name">The candidate file name.</param>
    /// <returns>The fully qualified candidate path.</returns>
    internal string CreateExecutable(string directory, string name = "blender.exe")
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

    /// <summary>Creates a numeric resource directory beside a fixture, the non-Windows version evidence.</summary>
    /// <param name="executable">A fixture created below this root.</param>
    /// <param name="version">The directory name, such as 5.1.</param>
    /// <returns>The created directory.</returns>
    internal string CreateVersionDirectory(string executable, string version)
    {
        var relative = Path.GetRelativePath(Root, executable);
        Assert.False(Path.IsPathRooted(relative));
        Assert.False(relative == ".." ||
                     relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal));
        return Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(executable)!, version)).FullName;
    }

    /// <summary>Creates a candidate whose metadata reads as version 5.0 or newer without launching anything.</summary>
    /// <returns>The candidate path, or null when this host offers no executable with readable version metadata.</returns>
    /// <remarks>
    ///     On Windows a system executable carrying a PE version resource (10.x) is copied under the Blender name;
    ///     elsewhere an inert stub gains a 5.1 directory, the adjacent-directory evidence the descriptor's profile reads.
    /// </remarks>
    internal string? TryCreateVersionedExecutable()
    {
        if (!OperatingSystem.IsWindows())
        {
            var stub = CreateExecutable("versioned", "blender");
            CreateVersionDirectory(stub, "5.1");
            return stub;
        }

        var system = Environment.GetFolderPath(Environment.SpecialFolder.System);
        foreach (var candidate in new[] { "where.exe", "cmd.exe", "notepad.exe" })
        {
            var source = Path.Combine(system, candidate);
            if (!File.Exists(source))
            {
                continue;
            }

            var information = FileVersionInfo.GetVersionInfo(source);
            if (string.IsNullOrWhiteSpace(information.FileVersion) || information.FileMajorPart < 5)
            {
                continue;
            }

            var parent = Directory.CreateDirectory(Path.Combine(Root, "versioned")).FullName;
            var path = Path.Combine(parent, "blender.exe");
            File.Copy(source, path);
            return path;
        }

        return null;
    }
}
