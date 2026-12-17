using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks the encoded-stream GLB boundary's filename policy, borrowed ownership and staged publication.</summary>
public sealed class GltfStreamExportTests : IDisposable
{
    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), "multitool-glb-stream-tests", Guid.NewGuid().ToString("N"));

    /// <summary>Removes only this test's unique directory after verifying its absolute containment in the owned root.</summary>
    public void Dispose()
    {
        var root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "multitool-glb-stream-tests")) +
                   Path.DirectorySeparatorChar;
        var directory = Path.GetFullPath(_directory);
        if (!directory.StartsWith(root, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Fixture escaped its owned temporary root.");
        }

        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>Existing GLB bytes publish exactly from a nonzero cursor, with replacement permitted only explicitly.</summary>
    /// <returns>Completion after exact bytes, final filename and source ownership are checked.</returns>
    [Fact]
    public async Task PublishesExactGlbFromCurrentCursorWithExplicitOverwrite()
    {
        var encoded = GlbImportFixture.Encode(GlbImportFixture.Scene());
        var wrapped = new byte[encoded.Length + 13];
        encoded.CopyTo(wrapped, 13);
        using var source = new MemoryStream(wrapped, false);
        source.Position = 13;
        Directory.CreateDirectory(_directory);
        var destination = Path.Combine(_directory, "model copy.v2.glb");
        await File.WriteAllBytesAsync(destination, [7, 11], TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<IOException>(() => GltfExporter.SaveEncodedAsync(source, encoded.Length,
            _directory, "model copy.v2", cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(new byte[] { 7, 11 },
            await File.ReadAllBytesAsync(destination, TestContext.Current.CancellationToken));
        Assert.True(source.CanRead);
        Assert.Equal(source.Length, source.Position);
        Assert.Single(Directory.GetFiles(_directory));

        source.Position = 13;
        var result = await GltfExporter.SaveEncodedAsync(source, encoded.Length,
            _directory, "model copy.v2", true, TestContext.Current.CancellationToken);
        Assert.Equal(destination, result);
        Assert.Equal(encoded, await File.ReadAllBytesAsync(result, TestContext.Current.CancellationToken));
        Assert.True(source.CanRead);
        Assert.Equal(source.Length, source.Position);
        Assert.Single(Directory.GetFiles(_directory));
    }

    /// <summary>Fragmented input requires neither a reported length nor seeking, and EOF remains owned by its caller.</summary>
    /// <param name="seekable">Whether the source advertises seeking, without permitting the borrower to use it.</param>
    /// <returns>Completion after every independently generated payload byte is verified.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PartialReadsBorrowStreamWithoutLengthOrSeek(bool seekable)
    {
        using var source = new FingerprintSourceTestStream
        {
            DeclaredLength = 70023,
            FragmentBytes = 997,
            Position = 11,
            Seekable = seekable,
            LengthFailure = new NotSupportedException("Length must not be requested."),
            PositionFailure = new NotSupportedException("Position must not be requested."),
            SeekFailure = new NotSupportedException("Input must not be rewound.")
        };
        const int remaining = 70012;
        var output = await GltfExporter.SaveEncodedAsync(source, remaining, _directory, "fragmented",
            cancellationToken: TestContext.Current.CancellationToken);
        var actual = await File.ReadAllBytesAsync(output, TestContext.Current.CancellationToken);
        var expected = Enumerable.Range(11, remaining).Select(static index => (byte)(index % 251)).ToArray();
        Assert.Equal(expected, actual);
        Assert.Equal(remaining, source.BytesRead);
        Assert.Equal(0, source.Disposals);
        Assert.True(source.Reads > 2);
        Assert.InRange(source.MaximumReadRequest, 1, 64 * 1024);
        Assert.Single(Directory.GetFiles(_directory));
    }

    /// <summary>Length mismatches, read failures and cancellation cannot replace an existing output or retain a stage.</summary>
    /// <param name="failure">The publication failure to exercise through the GLB adapter.</param>
    /// <returns>Completion after output preservation, stage cleanup and retained stream ownership are checked.</returns>
    [Theory]
    [InlineData("short")]
    [InlineData("excess")]
    [InlineData("read")]
    [InlineData("cancel")]
    public async Task FailedPublicationPreservesOutputAndCleansStage(string failure)
    {
        Directory.CreateDirectory(_directory);
        var output = Path.Combine(_directory, "kept.glb");
        await File.WriteAllBytesAsync(output, [17, 29], TestContext.Current.CancellationToken);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var readFailure = new IOException("Encoded source failed.");
        using var source = new FingerprintSourceTestStream
        {
            DeclaredLength = 4,
            FragmentBytes = 2,
            ReadFailure = failure == "read" ? readFailure : null,
            CancelAfterRead = failure == "cancel" ? cancellation : null
        };
        var expectedLength = failure == "short" ? 5 : failure == "excess" ? 3 : 4;
        var execution =
            GltfExporter.SaveEncodedAsync(source, expectedLength, _directory, "kept", true, cancellation.Token);
        if (failure == "short")
        {
            await Assert.ThrowsAsync<EndOfStreamException>(() => execution);
        }
        else if (failure == "excess")
        {
            await Assert.ThrowsAsync<InvalidDataException>(() => execution);
        }
        else if (failure == "read")
        {
            Assert.Same(readFailure, await Assert.ThrowsAsync<IOException>(() => execution));
        }
        else
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => execution);
        }

        Assert.Equal(new byte[] { 17, 29 },
            await File.ReadAllBytesAsync(output, TestContext.Current.CancellationToken));
        Assert.Single(Directory.GetFiles(_directory));
        Assert.Equal(0, source.Disposals);
    }

    /// <summary>Argument admission precedes source reads and creation of an output directory.</summary>
    /// <param name="invalid">The invalid argument to reject.</param>
    /// <returns>Completion after the filesystem remains untouched.</returns>
    [Theory]
    [InlineData("length")]
    [InlineData("unreadable")]
    [InlineData("directory")]
    [InlineData("../escape")]
    [InlineData("nested\\escape")]
    [InlineData("NUL")]
    [InlineData("invalid:name")]
    public async Task InvalidArgumentsDoNotCreateOutput(string invalid)
    {
        using var source = new FingerprintSourceTestStream();
        if (invalid == "unreadable")
        {
            source.Dispose();
        }

        var directory = invalid == "directory" ? " " : _directory;
        var stem = invalid is "length" or "unreadable" or "directory" ? "model" : invalid;
        await Assert.ThrowsAnyAsync<ArgumentException>(() => GltfExporter.SaveEncodedAsync(source,
            invalid == "length" ? -1 : 8, directory, stem, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(0, source.Reads);
        Assert.False(Directory.Exists(_directory));
    }
}
