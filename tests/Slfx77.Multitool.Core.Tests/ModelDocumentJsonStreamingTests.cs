// SPDX-License-Identifier: 0BSD

using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Inspection.Dump;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks bounded writes, cancellation, failures and borrowed destination ownership.</summary>
public sealed class ModelDocumentJsonStreamingTests
{
    /// <summary>A large exact blob is streamed through bounded writes to a nonseekable borrowed destination.</summary>
    [Fact]
    public void StreamsLargePayloadInChunksAndLeavesOutputOpen()
    {
        var bytes = Enumerable.Range(0, 1024 * 1024 + 7).Select(index => (byte)(index * 17)).ToArray();
        var document = BlobDocument(bytes);
        using var first = new DumpOutputStream();
        ModelDocumentJsonWriter.Write(first, document, TestContext.Current.CancellationToken);
        Assert.InRange(first.WriteCalls, 2, 32);
        Assert.InRange(first.MaximumWriteLength, 1, 128 * 1024);
        Assert.False(first.IsDisposed);
        using var parsed = JsonDocument.Parse(first.ToArray());
        Assert.Equal(bytes, parsed.RootElement.GetProperty("document").GetProperty("images")[0]
            .GetProperty("source").GetProperty("original").GetProperty("content").GetBytesFromBase64());
        using var second = new DumpOutputStream();
        ModelDocumentJsonWriter.Write(second, document, TestContext.Current.CancellationToken);
        Assert.Equal(first.ToArray(), second.ToArray());
        var originalLength = first.ToArray().Length;
        first.WriteByte(0x7f);
        Assert.Equal(originalLength + 1, first.ToArray().Length);
    }

    /// <summary>Pre-cancellation retains the exact token and prevents any destination write.</summary>
    [Fact]
    public void PreCancellationDoesNotTouchOrCloseOutput()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        using var output = new DumpOutputStream();
        var error = Assert.ThrowsAny<OperationCanceledException>(() =>
            ModelDocumentJsonWriter.Write(output, ScenePoseTestScenes.Single(), cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(0, output.WriteCalls);
        Assert.Empty(output.ToArray());
        Assert.False(output.IsDisposed);
    }

    /// <summary>Cancellation during a physical write stops the remaining blob and preserves destination ownership.</summary>
    [Fact]
    public void CancellationDuringOutputStopsBeforePublishingTheWholeBlob()
    {
        using var cancellation = new CancellationTokenSource();
        using var output = new DumpOutputStream { Written = cancellation.Cancel };
        var error = Assert.ThrowsAny<OperationCanceledException>(() =>
            ModelDocumentJsonWriter.Write(output, BlobDocument(new byte[1024 * 1024]), cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(1, output.WriteCalls);
        Assert.InRange(output.ToArray().Length, 1, 128 * 1024);
        Assert.False(output.IsDisposed);
    }

    /// <summary>The exact original output exception escapes without a retry or disposal of the borrowed stream.</summary>
    [Fact]
    public void DestinationFailurePropagatesUnchangedAndLeavesOutputOpen()
    {
        var failure = new IOException("Synthetic dump destination failure.");
        using var output = new DumpOutputStream { Failure = failure };
        Assert.Same(failure, Assert.Throws<IOException>(() =>
            ModelDocumentJsonWriter.Write(output, BlobDocument(new byte[1024 * 1024]),
                TestContext.Current.CancellationToken)));
        Assert.Equal(1, output.WriteCalls);
        Assert.Equal(7, output.ToArray().Length);
        Assert.False(output.IsDisposed);
    }

    /// <summary>Adds one opaque native image payload to the common triangle document for streaming-output tests.</summary>
    /// <param name="bytes">The payload bytes to place in the source image.</param>
    /// <returns>The triangle document with the supplied image content.</returns>
    private static ModelDocument BlobDocument(byte[] bytes)
    {
        var triangle = ScenePoseTestScenes.Single();
        return new ModelDocument("fixture", "same", triangle.Scenes, triangle.Nodes, triangle.Meshes,
            images:
            [
                new SceneImage("opaque", new SceneImageSource("native", new SceneTextureDescriptor(),
                    new SceneImagePayload("native", bytes)))
            ]);
    }

    private sealed class DumpOutputStream : Stream
    {
        private readonly MemoryStream _bytes = new();
        public Action? Written { get; init; }
        public IOException? Failure { get; init; }
        public int WriteCalls { get; private set; }
        public int MaximumWriteLength { get; private set; }
        public bool IsDisposed { get; private set; }

        /// <summary>Reports that this output-only fixture does not support reads.</summary>
        public override bool CanRead => false;

        /// <summary>Reports that the borrowed-output fixture does not support seeking.</summary>
        public override bool CanSeek => false;

        /// <summary>Reports write capability until the fixture has been disposed.</summary>
        public override bool CanWrite => !IsDisposed;

        /// <summary>Rejects length queries so streaming tests cannot depend on destination size inspection.</summary>
        public override long Length => throw new NotSupportedException();

        /// <summary>Rejects both position queries and repositioning to model a nonseekable destination.</summary>
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        /// <summary>Copies the captured output bytes for assertions without exposing the backing stream storage.</summary>
        /// <returns>A separate array containing all bytes accepted so far.</returns>
        public byte[] ToArray()
        {
            return _bytes.ToArray();
        }

        /// <summary>Performs no work because writes are immediately recorded in the in-memory fixture.</summary>
        public override void Flush()
        {
        }

        /// <summary>Rejects reads from this output-only fixture.</summary>
        /// <param name="buffer">The unused destination buffer.</param>
        /// <param name="offset">The unused buffer offset.</param>
        /// <param name="count">The unused requested read length.</param>
        /// <returns>No byte count; reading always throws.</returns>
        public override int Read(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }

        /// <summary>Rejects seeking so the writer must operate without repositioning its destination.</summary>
        /// <param name="offset">The unused requested displacement.</param>
        /// <param name="origin">The unused seek origin.</param>
        /// <returns>No position; seeking always throws.</returns>
        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        /// <summary>Rejects explicit resizing of the output fixture.</summary>
        /// <param name="value">The unused requested output length.</param>
        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        /// <summary>
        ///     Routes an array segment through the span writer so both entry points share write accounting and fault
        ///     injection.
        /// </summary>
        /// <param name="buffer">The source array.</param>
        /// <param name="offset">The first source byte.</param>
        /// <param name="count">The number of source bytes to offer.</param>
        public override void Write(byte[] buffer, int offset, int count)
        {
            Write(buffer.AsSpan(offset, count));
        }

        /// <summary>
        ///     Counts each live write and its offered length, then either stores at most seven bytes and throws the
        ///     configured failure or stores the whole span before invoking the callback.
        /// </summary>
        /// <param name="buffer">The output bytes offered by the JSON writer.</param>
        public override void Write(ReadOnlySpan<byte> buffer)
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            WriteCalls++;
            MaximumWriteLength = Math.Max(MaximumWriteLength, buffer.Length);
            if (Failure is { } failure)
            {
                _bytes.Write(buffer[..Math.Min(buffer.Length, 7)]);
                throw failure;
            }

            _bytes.Write(buffer);
            Written?.Invoke();
        }

        /// <summary>
        ///     Marks the fixture disposed, disposes its backing stream for managed cleanup and delegates to the base
        ///     implementation.
        /// </summary>
        /// <param name="disposing">Whether to dispose the managed backing stream.</param>
        protected override void Dispose(bool disposing)
        {
            IsDisposed = true;
            if (disposing)
            {
                _bytes.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
