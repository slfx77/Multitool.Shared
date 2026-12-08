// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Tests.IO;

/// <summary>Writes one small file in its own new temporary folder for mapped-source checks, and removes both.</summary>
/// <remarks>Dispose every source and mapping over the file first; Windows keeps a mapped file from being deleted.</remarks>
internal sealed class MappedFileTestFile : IDisposable
{
    /// <summary>Creates the folder and writes the bytes.</summary>
    /// <param name="bytes">The file's contents.</param>
    internal MappedFileTestFile(byte[] bytes)
    {
        DirectoryPath = Directory.CreateTempSubdirectory("multitool-mapped-source-test-").FullName;
        FilePath = Path.Combine(DirectoryPath, "source.bin");
        try
        {
            File.WriteAllBytes(FilePath, bytes);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>The folder this fixture created.</summary>
    internal string DirectoryPath { get; }

    /// <summary>The written file.</summary>
    internal string FilePath { get; }

    /// <summary>Deletes the file and then the folder, which must be empty.</summary>
    public void Dispose()
    {
        try
        {
            File.Delete(FilePath);
        }
        finally
        {
            Directory.Delete(DirectoryPath, false);
        }
    }
}
