// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Records;
using Slfx77.Multitool.WinUI.Records;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Records;

public sealed class RecordSelectionTests
{
    [Fact]
    public void ReturningToTheSameRowRejectsTheEarlierRead()
    {
        var state = new RecordSelectionState();
        var row = new RecordNode("a", "A");
        var first = state.Replace(row)!;
        var intervening = state.Replace(new RecordNode("b", "B"))!;
        var latest = state.Replace(row)!;

        Assert.Same(first.Record, latest.Record);
        Assert.False(state.IsCurrent(first));
        Assert.False(state.IsCurrent(intervening));
        Assert.True(state.IsCurrent(latest));
    }

    [Fact]
    public void ClearingTheSourceInvalidatesReadsEvenWhenTheNewSourceReusesTheRow()
    {
        var state = new RecordSelectionState();
        var row = new RecordNode("a", "A");
        var first = state.Replace(row)!;

        state.Replace(null);
        Assert.False(state.IsCurrent(first));
        var latest = state.Replace(row)!;
        Assert.False(state.IsCurrent(first));
        Assert.True(state.IsCurrent(latest));

        state.Replace(null);
        Assert.False(state.IsCurrent(latest));
    }
}
