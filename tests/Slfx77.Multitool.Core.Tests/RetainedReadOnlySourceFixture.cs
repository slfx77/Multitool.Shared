// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.IO;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Provides deterministic borrowed bytes or one exclusively created file for retained-source checks.</summary>
internal sealed class RetainedReadOnlySourceFixture : IDisposable
{
    private readonly string? _directory;
    private readonly string? _path;
    private readonly string? _replacementPath;

    /// <summary>Creates the requested backing storage before any tested source opens it.</summary>
    /// <param name="fileBacked">Whether sources retain a file handle instead of borrowing the byte array.</param>
    /// <param name="length">The number of fixture bytes, repeating after 251 positions.</param>
    internal RetainedReadOnlySourceFixture(bool fileBacked, int length = 32)
    {
        Bytes = Enumerable.Range(0, length).Select(static index => (byte)(index % 251)).ToArray();
        if (!fileBacked)
        {
            return;
        }

        _directory = Directory.CreateTempSubdirectory("multitool-retained-source-test-").FullName;
        _path = Path.Combine(_directory, "source.bin");
        _replacementPath = Path.Combine(_directory, "replacement.bin");
        try
        {
            using var file = new FileStream(_path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            file.Write(Bytes);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>Gets the expected original contents, which remain unchanged while sources borrow them.</summary>
    internal byte[] Bytes { get; }

    /// <summary>Removes only this fixture's exact files and its empty private directory.</summary>
    public void Dispose()
    {
        if (_directory is null)
        {
            return;
        }

        try
        {
            File.Delete(_path!);
        }
        finally
        {
            try
            {
                File.Delete(_replacementPath!);
            }
            finally
            {
                Directory.Delete(_directory, false);
            }
        }
    }

    /// <summary>Opens an independently owned source over the fixture's selected backing storage.</summary>
    /// <returns>The retained source, which the test must dispose before disposing this fixture.</returns>
    internal RetainedReadOnlySource OpenSource()
    {
        return _path is null
            ? new RetainedReadOnlySource(Bytes)
            : RetainedReadOnlySource.OpenFile(_path);
    }

    /// <summary>Replaces the directory entry while existing retained handles still identify the original bytes.</summary>
    /// <param name="replacement">The new pathname contents.</param>
    internal void ReplacePath(byte[] replacement)
    {
        using (var file = new FileStream(_replacementPath!, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            file.Write(replacement);
        }

        // Use the existing exporter's replacement path, which supports readers sharing delete access on Windows.
        File.Replace(_replacementPath!, _path!, null);
    }
}
