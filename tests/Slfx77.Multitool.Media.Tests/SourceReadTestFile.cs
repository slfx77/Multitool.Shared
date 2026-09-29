namespace Slfx77.Multitool.Media.Tests;

/// <summary>Owns one small temporary decoder input without copying fixtures or retaining backup generations.</summary>
internal sealed class SourceReadTestFile : IDisposable
{
    /// <summary>Creates a uniquely named temporary file with the requested initial bytes.</summary>
    /// <param name="bytes">The initial exact decoder input.</param>
    public SourceReadTestFile(byte[] bytes)
    {
        Path = System.IO.Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(Path, bytes);
        }
        catch
        {
            File.Delete(Path);
            throw;
        }
    }

    /// <summary>Gets the full path used as this input's fingerprint identity.</summary>
    public string Path { get; }

    /// <summary>Deletes only the temporary file owned by this fixture, tolerating an earlier deletion.</summary>
    public void Dispose()
    {
        File.Delete(Path);
    }
}
