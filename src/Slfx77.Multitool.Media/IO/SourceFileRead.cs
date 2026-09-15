using System.Text;

namespace Slfx77.Multitool.Media.IO;

/// <summary>Reads decoder inputs once, optionally recording the exact raw bytes before interpretation.</summary>
public static class SourceFileRead
{
    /// <summary>Reads a complete file and optionally records its full path and the returned bytes.</summary>
    /// <param name="path">The source file to read using the normal <see cref="File.ReadAllBytes(string)"/> behavior.</param>
    /// <param name="fingerprint">The optional owning read transcript; null uses the normal file operation directly.</param>
    /// <returns>The independently owned raw file bytes supplied to the fingerprint, without a second file read.</returns>
    /// <exception cref="OperationCanceledException">The fingerprint token is canceled before or after IO or during hashing.</exception>
    /// <remarks>File access failures propagate. Synchronous file IO is checked for cancellation around the read.</remarks>
    public static byte[] ReadAllBytes(string path, SourceReadFingerprint? fingerprint = null)
    {
        if (fingerprint is null) return File.ReadAllBytes(path);
        fingerprint.ThrowIfCancellationRequested();
        var fullPath = Path.GetFullPath(path);
        var bytes = File.ReadAllBytes(fullPath);
        fingerprint.ThrowIfCancellationRequested();
        fingerprint.Record(fullPath, bytes);
        fingerprint.ThrowIfCancellationRequested();
        return bytes;
    }

    /// <summary>Reads text with the normal UTF-8 default and BOM detection, optionally fingerprinting the raw file bytes.</summary>
    /// <param name="path">The source text file.</param>
    /// <param name="fingerprint">The optional read transcript; null delegates directly to <see cref="File.ReadAllText(string)"/>.</param>
    /// <returns>The decoded text, preserving the file reader's encoding detection and replacement behavior.</returns>
    /// <exception cref="OperationCanceledException">The fingerprint token is canceled around IO, hashing, or text decoding.</exception>
    /// <remarks>File access failures propagate. The fingerprint includes the BOM and undecodable raw bytes.</remarks>
    public static string ReadAllText(string path, SourceReadFingerprint? fingerprint = null)
    {
        if (fingerprint is null) return File.ReadAllText(path);
        var bytes = ReadAllBytes(path, fingerprint);
        fingerprint.ThrowIfCancellationRequested();
        using var stream = new MemoryStream(bytes, writable: false);
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var text = reader.ReadToEnd();
        fingerprint.ThrowIfCancellationRequested();
        return text;
    }
}
