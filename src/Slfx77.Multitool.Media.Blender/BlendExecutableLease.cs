// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Microsoft.Win32.SafeHandles;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Pins one hashed Blender executable for a complete write so its measured inverse schedule may apply.</summary>
/// <remarks>
///     The lease opens the executable for reading with read-only sharing, which refuses overwrite, rename and
///     delete while it is held; process creation from the same path remains compatible. It qualifies only a
///     drive-letter path on a local fixed volume, on Windows. After opening, the held handle's final path must equal the
///     requested path, so every path component is an ancestor of the hashed file and no link, junction, subst drive or
///     network redirection lies between them; every component must also be an ordinary file or directory. Renaming a
///     directory above an open file is assumed to be refused by the file system, so both later launches by that path
///     reach the hashed image. Hashing reads the executable once through the held handle. Every other outcome returns
///     no lease, and callers then use the executable-independent admitted profile.
/// </remarks>
internal sealed class BlendExecutableLease : IDisposable
{
    private readonly FileStream _stream;

    /// <summary>Takes ownership of the open, hashed executable stream.</summary>
    private BlendExecutableLease(FileStream stream, BlendInverseProfile profile, BlendRuntimeQualification.Entry runtime)
    {
        _stream = stream;
        Profile = profile;
        Runtime = runtime;
    }

    /// <summary>The qualified profile of the pinned executable.</summary>
    internal BlendInverseProfile Profile { get; }

    /// <summary>The exact measured runtime entry matched by the held executable's length and hash.</summary>
    internal BlendRuntimeQualification.Entry Runtime { get; }

    /// <summary>Requires a live held image and the same ordinary absolute path used for process creation.</summary>
    internal bool MatchesExecutablePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) || !_stream.CanRead)
        {
            return false;
        }
        try
        {
            return NamesRequestedPath(_stream.SafeFileHandle, path);
        }
        catch (Exception error) when (error is ObjectDisposedException or IOException or ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Releases the executable.</summary>
    public void Dispose()
    {
        _stream.Dispose();
    }

    /// <summary>Opens, checks and hashes an executable that a measured table entry may cover.</summary>
    /// <param name="executablePath">The path both native Blender processes will launch.</param>
    /// <param name="table">Measured executables; an entry must match the exact length and SHA-256.</param>
    /// <param name="token">Cancels hashing; the file is released on cancellation.</param>
    /// <returns>The held lease, or null when the admitted profile must be used.</returns>
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope",
        Justification = "The finally block disposes every untransferred stream. Only the successfully returned lease takes ownership before stream is cleared.")]
    internal static async Task<BlendExecutableLease?> AcquireAsync(string executablePath,
        IReadOnlyList<BlendRuntimeQualification.Entry> table, CancellationToken token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        ArgumentNullException.ThrowIfNull(table);
        token.ThrowIfCancellationRequested();
        if (!OperatingSystem.IsWindows() || !IsLocalFixedPath(executablePath))
        {
            return null;
        }

        FileStream? stream = null;
        try
        {
            stream = new FileStream(executablePath, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20,
                FileOptions.Asynchronous | FileOptions.SequentialScan);
            var length = stream.Length;
            if (!table.Any(entry => entry.Length == length) ||
                !NamesRequestedPath(stream.SafeFileHandle, executablePath) ||
                !HasOnlyOrdinaryComponents(executablePath))
            {
                return null;
            }

            var hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, token).ConfigureAwait(false));
            var entry = table.FirstOrDefault(candidate => candidate.Length == length &&
                                                          string.Equals(candidate.Sha256, hash,
                                                              StringComparison.Ordinal));
            if (entry is null)
            {
                return null;
            }

            var lease = new BlendExecutableLease(stream, BlendInverseProfile.Qualified(entry.Schedule, hash), entry);
            stream = null;
            return lease;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
        finally
        {
            if (stream is not null)
            {
                await stream.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    /// <summary>Accepts only a fully qualified drive-letter path on a local fixed volume.</summary>
    /// <param name="path">The located executable path.</param>
    /// <returns>Whether no network share or removable volume can supply the executable.</returns>
    private static bool IsLocalFixedPath(string path)
    {
        if (!Path.IsPathFullyQualified(path))
        {
            return false;
        }

        var root = Path.GetPathRoot(path);
        if (root is not { Length: 3 } || !char.IsAsciiLetter(root[0]) || root[1] != ':' || root[2] is not ('\\' or '/'))
        {
            return false;
        }

        return new DriveInfo(root).DriveType == DriveType.Fixed;
    }

    /// <summary>Requires the open handle's final path to name exactly the requested path.</summary>
    /// <param name="handle">The held executable handle.</param>
    /// <param name="path">The fully qualified path both native processes will launch.</param>
    /// <returns>Whether the handle's file is the file that path names, without any redirection.</returns>
    /// <remarks>
    ///     GetFinalPathNameByHandle resolves every link, junction and subst mapping and reports the volume's own
    ///     drive letter, so any redirection or alias yields a different path.
    /// </remarks>
    private static bool NamesRequestedPath(SafeFileHandle handle, string path)
    {
        var buffer = new char[1024];
        var length = GetFinalPathNameByHandle(handle, buffer, (uint)buffer.Length, 0);
        if (length == 0 || length >= buffer.Length)
        {
            return false;
        }

        var final = new string(buffer, 0, (int)length);
        const string prefix = @"\\?\";
        if (!final.StartsWith(prefix, StringComparison.Ordinal) ||
            final.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return string.Equals(final[prefix.Length..], Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Reads the normalized final DOS path of an open file.</summary>
    [DllImport("kernel32.dll", EntryPoint = "GetFinalPathNameByHandleW", CharSet = CharSet.Unicode,
        ExactSpelling = true,
        SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern uint
        GetFinalPathNameByHandle(SafeFileHandle file, [Out] char[] path, uint length, uint flags);

    /// <summary>Requires the file and every parent directory to exist without a reparse point.</summary>
    /// <param name="path">The fully qualified executable path, checked after its handle is open.</param>
    /// <returns>Whether no component can redirect the path.</returns>
    private static bool HasOnlyOrdinaryComponents(string path)
    {
        FileSystemInfo? component = new FileInfo(path);
        while (component is not null)
        {
            component.Refresh();
            if (!component.Exists || component.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                return false;
            }

            component = component is FileInfo file ? file.Directory : ((DirectoryInfo)component).Parent;
        }

        return true;
    }
}
