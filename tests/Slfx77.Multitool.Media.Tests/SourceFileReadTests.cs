using Slfx77.Multitool.Media.IO;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Verifies that file fingerprints describe the bytes returned to decoders, including text encoding bytes.</summary>
public sealed class SourceFileReadTests
{
    /// <summary>A same-length file mutation changes the next identity without changing the already observed read.</summary>
    [Fact]
    public void FileMutationAndCallerMutationDoNotRewritePriorRead()
    {
        using var file = new SourceReadTestFile([1, 2, 3]);
        var timestamp = File.GetLastWriteTimeUtc(file.Path);
        using var first = new SourceReadFingerprint();
        var bytes = SourceFileRead.ReadAllBytes(System.IO.Path.GetRelativePath(Environment.CurrentDirectory, file.Path), first);
        Assert.Equal(new byte[] { 1, 2, 3 }, bytes);
        File.WriteAllBytes(file.Path, [4, 5, 6]);
        File.SetLastWriteTimeUtc(file.Path, timestamp);
        bytes[0] = 99;
        using var expected = new SourceReadFingerprint();
        expected.Record(file.Path, [1, 2, 3]);
        Assert.Equal(expected.Complete(), first.Complete());

        using var next = new SourceReadFingerprint();
        Assert.Equal(new byte[] { 4, 5, 6 }, SourceFileRead.ReadAllBytes(file.Path, next));
        Assert.NotEqual(first.Complete(), next.Complete());
    }

    /// <summary>UTF-8 defaults, supported BOMs, empty text and invalid bytes match the platform file reader.</summary>
    [Theory]
    [InlineData("", "")]
    [InlineData("41C3A9", "Aé")]
    [InlineData("EFBBBF41C3A9", "Aé")]
    [InlineData("FFFE4100E900", "Aé")]
    [InlineData("FEFF004100E9", "Aé")]
    [InlineData("FFFE000041000000E9000000", "Aé")]
    [InlineData("0000FEFF00000041000000E9", "Aé")]
    [InlineData("FF", "\ufffd")]
    public void TrackedTextPreservesEncodingAndRawFingerprint(string hex, string expectedText)
    {
        var bytes = Convert.FromHexString(hex);
        using var file = new SourceReadTestFile(bytes);
        using var fingerprint = new SourceReadFingerprint();
        Assert.Equal(expectedText, SourceFileRead.ReadAllText(file.Path, fingerprint));
        Assert.Equal(File.ReadAllText(file.Path), expectedText);
        using var expected = new SourceReadFingerprint();
        expected.Record(file.Path, bytes);
        Assert.Equal(expected.Complete(), fingerprint.Complete());
        Assert.Equal(1, fingerprint.Count);
    }

    /// <summary>Encoding bytes remain significant even when two versions decode to identical text.</summary>
    [Fact]
    public void ByteOrderMarkIsPartOfSourceIdentity()
    {
        using var file = new SourceReadTestFile([0x41]);
        using var plain = new SourceReadFingerprint();
        var text = SourceFileRead.ReadAllText(file.Path, plain);
        File.WriteAllBytes(file.Path, [0xef, 0xbb, 0xbf, 0x41]);
        using var marked = new SourceReadFingerprint();
        Assert.Equal(text, SourceFileRead.ReadAllText(file.Path, marked));
        Assert.NotEqual(plain.Complete(), marked.Complete());
    }

    /// <summary>Unavailable fingerprints continue to return bytes and decoded text without publishing partial keys.</summary>
    [Fact]
    public void UnavailableFingerprintDoesNotPreventDecoding()
    {
        using var file = new SourceReadTestFile([0x41, 0xc3, 0xa9]);
        using var fingerprint = new SourceReadFingerprint();
        fingerprint.Record("\ud800", []);
        Assert.Equal(new byte[] { 0x41, 0xc3, 0xa9 }, SourceFileRead.ReadAllBytes(file.Path, fingerprint));
        Assert.Equal("Aé", SourceFileRead.ReadAllText(file.Path, fingerprint));
        Assert.Null(fingerprint.Complete());
    }

    /// <summary>Cancellation is checked before accessing even a missing file, including disabled transcripts.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CanceledReadsDoNotAccessTheFilesystem(bool unavailable)
    {
        using var cancellation = new CancellationTokenSource();
        using var fingerprint = new SourceReadFingerprint(cancellation.Token);
        if (unavailable) fingerprint.Record("\ud800", []);
        var missing = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => SourceFileRead.ReadAllBytes(missing, fingerprint));
        Assert.Throws<OperationCanceledException>(() => SourceFileRead.ReadAllText(missing, fingerprint));
    }

    /// <summary>Untracked reads keep the existing file API results and missing-file exceptions.</summary>
    [Fact]
    public void NullFingerprintDelegatesExistingFileBehavior()
    {
        using var file = new SourceReadTestFile([0xef, 0xbb, 0xbf, 0x41]);
        Assert.Equal(File.ReadAllBytes(file.Path), SourceFileRead.ReadAllBytes(file.Path));
        Assert.Equal(File.ReadAllText(file.Path), SourceFileRead.ReadAllText(file.Path));
        File.Delete(file.Path);
        Assert.Throws<FileNotFoundException>(() => SourceFileRead.ReadAllBytes(file.Path));
        Assert.Throws<FileNotFoundException>(() => SourceFileRead.ReadAllText(file.Path));
    }
}
