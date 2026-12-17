using System.Runtime.ExceptionServices;
using Microsoft.Win32.SafeHandles;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Owns one small temporary file and its shared readable handle for range-stream checks.</summary>
internal sealed class ReadOnlyFileRangeFixture : IDisposable
{
    private readonly string _directory;
    private readonly FileStream _owner;
    private readonly string _path;

    /// <summary>Writes deterministic bytes through the same handle later borrowed by the tested streams.</summary>
    /// <param name="length">The small fixture length; byte values repeat after 251 positions.</param>
    internal ReadOnlyFileRangeFixture(int length = 32)
    {
        _directory = Directory.CreateTempSubdirectory("multitool-range-test-").FullName;
        _path = Path.Combine(_directory, "range.bin");
        FileStream? owner = null;
        try
        {
            owner = new FileStream(_path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.Read,
                4096, FileOptions.Asynchronous | FileOptions.RandomAccess);
            Bytes = Enumerable.Range(0, length).Select(static index => (byte)(index % 251)).ToArray();
            owner.Write(Bytes);
            owner.Flush();
            _owner = owner;
        }
        catch (Exception failure)
        {
            try
            {
                Cleanup(owner, owner is not null ? _path : null, _directory);
            }
            catch (Exception cleanupFailure)
            {
                failure.Data["ReadOnlyFileRangeFixture.CleanupFailure"] = cleanupFailure;
            }

            throw;
        }
    }

    /// <summary>Gets the independent expected bytes before any intentional truncation.</summary>
    internal byte[] Bytes { get; }

    /// <summary>Gets the fixture-owned handle, which tested streams must never dispose.</summary>
    internal SafeFileHandle Handle => _owner.SafeFileHandle;

    /// <summary>Gets the owner stream position to detect accidental shared-cursor mutation.</summary>
    internal long OwnerPosition => _owner.Position;

    /// <summary>Closes the exact owned handle and removes only this fixture's file and empty directory.</summary>
    public void Dispose()
    {
        Cleanup(_owner, _path, _directory);
    }

    /// <summary>Truncates the actual file after a range has captured its original length.</summary>
    /// <param name="length">The new file length used to exercise premature end-of-file handling.</param>
    internal void Truncate(long length)
    {
        _owner.SetLength(length);
    }

    /// <summary>Attempts every owned cleanup step, retaining the first failure after handle, file and directory cleanup.</summary>
    /// <param name="owner">The successfully opened handle, or null when opening failed.</param>
    /// <param name="path">The exact file after successful exclusive creation, or null when ownership was not acquired.</param>
    /// <param name="directory">The exclusively created directory, removed only when empty.</param>
    /// <exception cref="IOException">A cleanup step fails; later owned cleanup is still attempted.</exception>
    private static void Cleanup(FileStream? owner, string? path, string directory)
    {
        Exception? failure = null;
        try
        {
            owner?.Dispose();
        }
        catch (Exception error)
        {
            failure = error;
        }
        finally
        {
            try
            {
                if (path is not null)
                {
                    File.Delete(path);
                }
            }
            catch (Exception error)
            {
                failure ??= error;
            }
            finally
            {
                try
                {
                    Directory.Delete(directory, false);
                }
                catch (Exception error)
                {
                    failure ??= error;
                }
            }
        }

        if (failure is not null)
        {
            ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }
}
