// SPDX-License-Identifier: 0BSD

using System.Text;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks bounded clock domains and receipt identity before observations reach native time bounds.</summary>
public sealed class BlendDirectRigClockProbeTests
{
    private const uint First = 0x3f800000;
    private const uint Last = First + 3;
    private const string GoodRow = """
        {"id":7,"firstBits":1065353216,"lastBits":1065353219,"count":4,"maxParameterError":0.000001}
        """;

    /// <summary>Mutable caller arrays are copied and an empty request remains empty.</summary>
    [Fact]
    public void RequestAdmissionOwnsTheOriginalControls()
    {
        var request = Request();
        var copy = Assert.Single(BlendDirectRigClockProbe.ValidateAndCopy([request], TestContext.Current.CancellationToken));
        request.Frames[1] = 2.5f;
        Assert.Equal(1f, copy.Frames[1]);
        Assert.Equal(First, copy.FirstBits);
        Assert.Equal(Last, copy.LastBits);
        Assert.Empty(BlendDirectRigClockProbe.ValidateAndCopy([], TestContext.Current.CancellationToken));
    }

    /// <summary>Every request is validated before process admission, including complete range and identity bounds.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void InvalidRequestDomainsAreRefused(int failure)
    {
        var request = failure switch
        {
            0 => Request() with { Frames = [0, 1, 3] },
            1 => Request() with { Frames = [0, float.NaN, 2, 3] },
            2 => Request() with { Frames = [0, 2, 1, 3] },
            3 => Request() with { FirstBits = Last, LastBits = First },
            4 => Request() with { LastBits = 0x7f800000 },
            _ => Request() with { FirstBits = 0 }
        };
        Assert.Throws<ArgumentException>(() =>
            BlendDirectRigClockProbe.ValidateAndCopy([request], TestContext.Current.CancellationToken));
    }

    /// <summary>The inclusive bit-domain budget admits its exact limit and rejects one additional frame.</summary>
    [Fact]
    public void AggregateBudgetsAreCheckedBeforeAnyNativeWork()
    {
        var token = TestContext.Current.CancellationToken;
        var full = Request() with { LastBits = 0x40000000 - 1 };
        Assert.Single(BlendDirectRigClockProbe.ValidateAndCopy([full], token));
        Assert.Throws<NotSupportedException>(() =>
            BlendDirectRigClockProbe.ValidateAndCopy([full with { LastBits = 0x40000000 }], token));
        Assert.Throws<ArgumentException>(() => BlendDirectRigClockProbe.ValidateAndCopy([Request(), Request()], token));
        var clocks = Enumerable.Range(0, BlendDirectRigClockProbe.MaximumClocks + 1)
            .Select(index => Request() with { Id = index }).ToArray();
        Assert.Throws<NotSupportedException>(() => BlendDirectRigClockProbe.ValidateAndCopy(clocks, token));
    }

    /// <summary>An omitted native row is a legitimate refusal, while returned rows retain their exact complete range.</summary>
    [Fact]
    public void ReceiptMayContainOnlySuccessfullyMeasuredRows()
    {
        var token = TestContext.Current.CancellationToken;
        var result = Assert.Single(BlendDirectRigClockProbe.ReadReceipt([Request(), Request() with { Id = 8 }],
            "test-build", Receipt(GoodRow), token));
        Assert.Equal(new BlendDirectRigClockReceipt(7, First, Last, 4, .000001), result);
        Assert.Empty(BlendDirectRigClockProbe.ReadReceipt([Request()], "test-build", Receipt(string.Empty), token));
    }

    /// <summary>Native data cannot narrow another clock or publish an incomplete or invalid bound.</summary>
    [Theory]
    [InlineData("\"id\":7", "\"id\":9")]
    [InlineData("1065353216", "1065353217")]
    [InlineData("1065353219", "1065353218")]
    [InlineData("\"count\":4", "\"count\":3")]
    [InlineData("0.000001", "-1")]
    [InlineData("0.000001", "1e999")]
    public void MismatchedReceiptRowsAreRejected(string original, string replacement)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(replacement);
        var bytes = Receipt(GoodRow.Replace(original, replacement, StringComparison.Ordinal));
        Assert.Throws<InvalidDataException>(() => BlendDirectRigClockProbe.ReadReceipt([Request()], "test-build",
            bytes, TestContext.Current.CancellationToken));
    }

    /// <summary>Repeated identities/properties, malformed JSON and a different runtime build are not observations.</summary>
    [Fact]
    public void ReceiptProtocolAndUniquenessAreRequired()
    {
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<InvalidDataException>(() => BlendDirectRigClockProbe.ReadReceipt(
            [Request(), Request() with { Id = 8 }], "test-build", Receipt(GoodRow + "," + GoodRow), token));
        Assert.Throws<InvalidDataException>(() => BlendDirectRigClockProbe.ReadReceipt([Request()], "other-build",
            Receipt(GoodRow), token));
        Assert.Throws<InvalidDataException>(() => BlendDirectRigClockProbe.ReadReceipt([Request()], "test-build",
            Receipt(GoodRow, 2), token));
        Assert.Throws<InvalidDataException>(() => BlendDirectRigClockProbe.ReadReceipt([Request()], "test-build",
            Receipt(GoodRow.Replace("\"id\":7", "\"id\":7,\"id\":7", StringComparison.Ordinal)), token));
        Assert.Throws<InvalidDataException>(() => BlendDirectRigClockProbe.ReadReceipt([Request()], "test-build",
            Encoding.UTF8.GetBytes("{"), token));
    }

    /// <summary>Cancellation is retained rather than converted into a missing native row.</summary>
    [Fact]
    public void CancellationPreventsRequestAndReceiptPublication()
    {
        var token = new CancellationToken(true);
        Assert.Equal(token, Assert.Throws<OperationCanceledException>(() =>
            BlendDirectRigClockProbe.ValidateAndCopy([Request()], token)).CancellationToken);
        Assert.Equal(token, Assert.Throws<OperationCanceledException>(() =>
            BlendDirectRigClockProbe.ReadReceipt([Request()], "test-build", Receipt(GoodRow), token)).CancellationToken);
    }

    private static BlendDirectRigClockRequest Request() => new(7, [0, 1, 2, 3], First, Last);

    private static byte[] Receipt(string rows, int version = 1) =>
        Encoding.UTF8.GetBytes($$"""{"version":{{version}},"buildHash":"test-build","clocks":[{{rows}}]}""");
}
