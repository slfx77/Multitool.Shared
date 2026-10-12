using Slfx77.Multitool.Core.IO;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.IO;

/// <summary>Checks borrowed source observation where parsers catch failures or add operation context.</summary>
public sealed class SourceReadObservationStreamTests
{
    /// <summary>A swallowed delegated read failure remains the original exception, without changing source ownership.</summary>
    [Fact]
    public void CaughtReadFailureRetainsOriginalIdentity()
    {
        var failure = new IOException("original CUT read failed");
        using var source = new BorrowedRangeTestStream { ReadFailure = failure };
        using var observer = new SourceReadObservationStream(source);

        var delegated = Assert.Throws<IOException>(() => observer.ReadByte());
        var reported = Assert.Throws<IOException>(() => observer.ThrowIfSourceFailed());

        Assert.Same(failure, delegated);
        Assert.Same(failure, reported);
        Assert.True(source.CanRead);
        Assert.Equal(0, source.Position);
    }

    /// <summary>An enabled seek failure is retained while a caller's later combined operation context remains intact.</summary>
    [Fact]
    public void SeekFailureAndLaterOperationContextRemainObservable()
    {
        using var source = new MemoryStream([1, 2, 3]);
        using var observer = new SourceReadObservationStream(source, allowSeek: true);

        var original = Assert.Throws<IOException>(() => observer.Seek(-1, SeekOrigin.Begin));
        var later = new AggregateException("metadata and cleanup failed", original,
            new IOException("cleanup context"));
        var contextual = Assert.Throws<AggregateException>(() => observer.ThrowIfSourceFailed(later));
        var first = Assert.Throws<IOException>(() => observer.ThrowIfSourceFailed());

        Assert.Same(later, contextual);
        Assert.Same(original, first);
        Assert.Equal(0, source.Position);
        Assert.True(source.CanRead);
    }

    /// <summary>A later source operation attaches its original failure without replacing the first read failure.</summary>
    [Fact]
    public void LaterSourceFailureUsesSharedDiagnosticContext()
    {
        var readFailure = new IOException("member read failed");
        using var source = new BorrowedRangeTestStream { ReadFailure = readFailure };
        using var observer = new SourceReadObservationStream(source, allowSeek: true);
        Assert.Same(readFailure, Assert.Throws<IOException>(() => observer.ReadByte()));
        source.FailingPosition = 7;

        var restoration = Assert.Throws<IOException>(() => observer.Position = 7);
        var reported = Assert.Throws<IOException>(() => observer.ThrowIfSourceFailed());

        Assert.Same(source.RestoreFailure, restoration);
        Assert.Same(readFailure, reported);
        Assert.Same(restoration, readFailure.Data["SourceReadObservationStream.FollowupFailure"]);
        Assert.True(source.CanRead);
    }

    /// <summary>A range's combined read and restoration failure cannot become a successful format fallback.</summary>
    [Fact]
    public void CaughtReadAndRestoreAggregateRemainsSourceFailure()
    {
        var readFailure = new IOException("original range read failed");
        using var source = new BorrowedRangeTestStream { ReadFailure = readFailure };
        source.Position = 7;
        source.FailingPosition = 7;
        using var range = new BorrowedReadOnlyRangeStream(source, 2, 4);
        using var observer = new SourceReadObservationStream(range);

        var original = Assert.Throws<AggregateException>(() => observer.ReadByte());
        var reported = Assert.Throws<AggregateException>(() => observer.ThrowIfSourceFailed());

        Assert.Same(original, reported);
        Assert.Collection(reported.InnerExceptions,
            failure => Assert.Same(readFailure, failure),
            failure => Assert.Same(source.RestoreFailure, failure));
        Assert.Equal(0, range.Position);
        Assert.True(source.CanRead);
    }

    /// <summary>The same InvalidDataException type is attributed to the source only when a delegated operation raised it.</summary>
    [Fact]
    public void DecoderCaughtInvalidDataIsDistinctFromOrdinaryFormatFailure()
    {
        var original = new InvalidDataException("source reported invalid data");
        using var source = new BorrowedRangeTestStream { ReadFailure = original };
        using var observer = new SourceReadObservationStream(source);
        Assert.Same(original, Assert.Throws<InvalidDataException>(() => observer.ReadByte()));
        Assert.Same(original, Assert.Throws<InvalidDataException>(() => observer.ThrowIfSourceFailed()));

        using var healthySource = new MemoryStream([0]);
        using var healthyObserver = new SourceReadObservationStream(healthySource);
        Assert.Equal(0, healthyObserver.ReadByte());
        var formatFailure = new InvalidDataException("unsupported format header");

        Assert.Null(Record.Exception(() => healthyObserver.ThrowIfSourceFailed(formatFailure)));
        Assert.Null(Record.Exception(() => healthyObserver.ThrowIfSourceFailed()));
        Assert.True(healthySource.CanRead);
    }

    /// <summary>Forward-only defaults and explicit seek access leave the original cursor and lifetime with the caller.</summary>
    [Fact]
    public void BorrowedLifetimeAndSeekChoicesDoNotCreateSourceOwnership()
    {
        using var source = new MemoryStream([10, 11, 12, 13]);
        source.Position = 1;
        using (var forward = new SourceReadObservationStream(source))
        {
            Assert.True(forward.CanRead);
            Assert.False(forward.CanSeek);
            Assert.False(forward.CanWrite);
            Assert.Equal(11, forward.ReadByte());
            Assert.Throws<NotSupportedException>(() => forward.Seek(0, SeekOrigin.Begin));
            Assert.Throws<NotSupportedException>(() => forward.Length);
            Assert.Null(Record.Exception(() => forward.ThrowIfSourceFailed()));
        }
        Assert.True(source.CanRead);
        Assert.Equal(2, source.Position);

        using (var seekable = new SourceReadObservationStream(source, allowSeek: true))
        {
            Assert.True(seekable.CanSeek);
            Assert.Equal(4, seekable.Length);
            Assert.Equal(1, seekable.Seek(-1, SeekOrigin.Current));
            seekable.Position = 3;
            Assert.Equal(13, seekable.ReadByte());
            Assert.Equal(4, source.Position);
        }
        Assert.True(source.CanRead);
        source.Position = 0;
        Assert.Equal(10, source.ReadByte());
    }
}
