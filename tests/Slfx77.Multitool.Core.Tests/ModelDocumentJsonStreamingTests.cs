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
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => !IsDisposed;
        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public byte[] ToArray()
        {
            return _bytes.ToArray();
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            Write(buffer.AsSpan(offset, count));
        }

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

        protected override void Dispose(bool disposing)
        {
            IsDisposed = true;
            if (disposing) _bytes.Dispose();
            base.Dispose(disposing);
        }
    }
}
