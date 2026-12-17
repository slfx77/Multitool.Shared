// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exact image ownership, bounded admission, and borrowed asynchronous output.</summary>
public sealed class SceneImagePayloadTests
{
    /// <summary>Caller and returned-array mutations cannot change the original bytes or their known SHA-256 digest.</summary>
    [Fact]
    public void OwnsExactBytesAndDigestWithoutNormalizingTheContainer()
    {
        byte[] input = [97, 98, 99];
        var payload = new SceneImagePayload(" Native.Container ", input);
        input[0] = 0;
        var returned = payload.CopyContent();
        returned[1] = 0;

        Assert.Equal(" Native.Container ", payload.Container);
        Assert.Equal(3, payload.ByteLength);
        Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", payload.Sha256);
        Assert.Equal(new byte[] { 97, 98, 99 }, payload.CopyContent());
        Assert.NotSame(returned, payload.CopyContent());
        Assert.Equal(payload.Sha256, new SceneImagePayload("different", new byte[] { 97, 98, 99 }).Sha256);
    }

    /// <summary>Empty source bytes remain representable with their exact well-known content digest.</summary>
    [Fact]
    public void EmptyContentHasAnExactIdentity()
    {
        var payload = new SceneImagePayload("unknown", ReadOnlySpan<byte>.Empty, 1);
        Assert.Equal(0, payload.ByteLength);
        Assert.Empty(payload.CopyContent());
        Assert.Equal("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", payload.Sha256);
    }

    /// <summary>
    ///     A small supplied budget is inclusive, rejects excessive input, and can be raised without allocating its
    ///     capacity.
    /// </summary>
    [Fact]
    public void EnforcesTheCallerLimitBeforeOwningContent()
    {
        byte[] content = [1, 2, 3];
        Assert.Equal(3, new SceneImagePayload("png", content, 3).ByteLength);
        Assert.Equal(3, new SceneImagePayload("png", content, int.MaxValue).ByteLength);
        Assert.Equal("content", Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneImagePayload("png", content, 2)).ParamName);
        Assert.Equal("maximumBytes", Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneImagePayload("png", content, 0)).ParamName);
        Assert.Equal("maximumBytes", Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneImagePayload("png", content, -1)).ParamName);
        Assert.Equal(new byte[] { 1, 2, 3 }, content);
    }

    /// <summary>Absent or blank container identities are rejected without inventing a format label.</summary>
    /// <param name="container">An invalid source container label.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t")]
    public void RejectsBlankContainerLabels(string? container)
    {
        Assert.Equal("container", Assert.ThrowsAny<ArgumentException>(() =>
            new SceneImagePayload(container!, new byte[] { 1 })).ParamName);
    }

    /// <summary>Asynchronous output appends exact bytes while leaving stream position, flushing, and lifetime to the caller.</summary>
    [Fact]
    public async Task WritesExactContentWithoutClosingOrFlushingTheDestination()
    {
        var payload = new SceneImagePayload("native", new byte[] { 1, 2, 3 });
        using var destination = new CapabilityReportOutputStream();
        destination.WriteByte(9);
        await payload.WriteToAsync(destination, TestContext.Current.CancellationToken);

        Assert.Equal(new byte[] { 9, 1, 2, 3 }, destination.ToArray());
        Assert.Equal(4, destination.Position);
        Assert.Equal(1, destination.AsyncWrites);
        Assert.Equal(0, destination.SynchronousWrites);
        Assert.Equal(0, destination.AsyncFlushes);
        Assert.Equal(0, destination.SynchronousFlushes);
        Assert.False(destination.IsDisposed);
        destination.WriteByte(8);
        Assert.Equal(5, destination.Length);
    }

    /// <summary>Cancellation is observed before any destination write and retains the caller's original token.</summary>
    [Fact]
    public async Task CanceledWriteDoesNotTouchOrCloseTheDestination()
    {
        var payload = new SceneImagePayload("native", new byte[] { 1 });
        using var destination = new CapabilityReportOutputStream();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            payload.WriteToAsync(destination, cancellation.Token).AsTask());

        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(0, destination.AsyncWrites);
        Assert.Equal(0, destination.Length);
        Assert.False(destination.IsDisposed);
    }

    /// <summary>Destination failures retain the original exception, accepted prefix, and caller ownership.</summary>
    [Fact]
    public async Task WriteFailurePropagatesWithoutClosingTheDestination()
    {
        byte[] content = [1, 2, 3, 4, 5, 6, 7, 8, 9];
        var payload = new SceneImagePayload("native", content);
        var failure = new IOException("Synthetic image destination failure.");
        using var destination = new CapabilityReportOutputStream { WriteFailure = failure };

        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() =>
            payload.WriteToAsync(destination, TestContext.Current.CancellationToken).AsTask()));

        Assert.Equal(content[..8], destination.ToArray());
        Assert.Equal(1, destination.AsyncWrites);
        Assert.False(destination.IsDisposed);
        Assert.Equal(content, payload.CopyContent());
    }
}
