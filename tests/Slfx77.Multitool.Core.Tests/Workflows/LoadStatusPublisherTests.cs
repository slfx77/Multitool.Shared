// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Workflows;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Workflows;

/// <summary>Checks that a loader's tallies reach the status text only when a count changes.</summary>
public sealed class LoadStatusPublisherTests
{
    /// <summary>The first reading always shows; an unchanged reading writes nothing.</summary>
    [Fact]
    public void WritesOnlyWhenACountChanged()
    {
        var shown = new List<(string Key, object?[] Arguments)>();
        var cells = new LoadTally();
        var models = new LoadTally();
        var publisher = new LoadStatusPublisher((key, arguments) => shown.Add((key, arguments)), "Map.Loading", null, null,
            [cells, models]);

        Assert.True(publisher.Tick());
        Assert.False(publisher.Tick());
        cells.AddTotal(640);
        models.AddTotal(141_046);
        cells.Add(212);
        models.Add(98_412);
        Assert.True(publisher.Tick());
        Assert.False(publisher.Tick());

        Assert.Equal(2, shown.Count);
        Assert.Equal("Map.Loading", shown[1].Key);
        Assert.Equal(new object?[] { 212L, 640L, 98_412L, 141_046L }, shown[1].Arguments);
    }

    /// <summary>The final text gets the last counts, and later readings stay silent.</summary>
    [Fact]
    public void FinishShowsTheFinalCountsOnce()
    {
        var shown = new List<(string Key, object?[] Arguments)>();
        var cells = new LoadTally();
        var publisher = new LoadStatusPublisher((key, arguments) => shown.Add((key, arguments)), "Map.Loading", null, null,
            [cells]);
        publisher.Tick();
        cells.Set(80, 80);

        publisher.Finish("Map.Loaded");
        publisher.Finish("Map.Loaded");
        cells.Add();
        Assert.False(publisher.Tick());

        Assert.Equal(2, shown.Count);
        Assert.Equal("Map.Loaded", shown[1].Key);
        Assert.Equal(new object?[] { 80L, 80L }, shown[1].Arguments);
    }

    /// <summary>The progress display moves by the mean of the tallies, so few cells and many models weigh the same.</summary>
    [Fact]
    public void ProgressIsTheMeanOfTheTallies()
    {
        var host = new WindowProgressTestHost();
        using var controller = host.Controller;
        using var scope = controller.Begin("Map");
        var cells = new LoadTally();
        var models = new LoadTally();
        var waiting = new LoadTally();
        var publisher = new LoadStatusPublisher((_, _) => { }, "Map.Loading", null, scope, [cells, models, waiting]);
        cells.Set(1, 4);
        models.Set(750, 1000);

        publisher.Tick();
        host.Drain();

        Assert.Equal(0.5, host.Published[^1]!.Fraction, 3);
    }

    /// <summary>Counts added from several threads at once are all kept.</summary>
    [Fact]
    public void TalliesKeepEveryCountFromSeveralThreads()
    {
        var tally = new LoadTally();
        Parallel.For(0, 8, _ =>
        {
            for (var index = 0; index < 10_000; index++)
            {
                tally.AddTotal(1);
                tally.Add();
            }
        });

        Assert.Equal(80_000, tally.Done);
        Assert.Equal(80_000, tally.Total);
        tally.Reset();
        Assert.Equal(0, tally.Done);
        Assert.Equal(0, tally.Total);
    }

    /// <summary>A load that cannot count yet shows its plain text, then the counts once a total is known.</summary>
    [Fact]
    public void ShowsThePlainTextUntilATotalIsKnown()
    {
        var shown = new List<(string Key, object?[] Arguments)>();
        var host = new WindowProgressTestHost();
        using var controller = host.Controller;
        using var scope = controller.Begin("Model");
        var meshes = new LoadTally();
        var publisher = new LoadStatusPublisher((key, arguments) => shown.Add((key, arguments)), "Model.Loading",
            "Model.Reading", scope, [meshes]);

        Assert.True(publisher.Tick());
        meshes.Add();
        Assert.False(publisher.Tick());
        host.Drain();
        Assert.True(host.Published[^1]!.Indeterminate);
        meshes.AddTotal(4);
        Assert.True(publisher.Tick());
        host.Drain();

        Assert.Equal(2, shown.Count);
        Assert.Equal("Model.Reading", shown[0].Key);
        Assert.Empty(shown[0].Arguments);
        Assert.Equal("Model.Loading", shown[1].Key);
        Assert.Equal(new object?[] { 1L, 4L }, shown[1].Arguments);
        Assert.False(host.Published[^1]!.Indeterminate);
        Assert.Equal(0.25, host.Published[^1]!.Fraction, 3);
    }

    /// <summary>A load that never counted ends on its plain text, not on "0 of 0".</summary>
    [Fact]
    public void FinishWithoutATotalShowsThePlainText()
    {
        var shown = new List<(string Key, object?[] Arguments)>();
        var publisher = new LoadStatusPublisher((key, arguments) => shown.Add((key, arguments)), "Model.Loading",
            "Model.Reading", null, [new LoadTally()]);
        publisher.Tick();

        publisher.Finish("Model.Loaded", "Model.Shown");

        Assert.Equal("Model.Shown", shown[^1].Key);
        Assert.Empty(shown[^1].Arguments);
    }

    /// <summary>A pair set while it is being read comes back whole, never a new total with an old done count.</summary>
    /// <returns>The finished check.</returns>
    [Fact]
    public async Task APairSetWhileReadingComesBackWhole()
    {
        var tally = new LoadTally();
        using var stop = new CancellationTokenSource();
        var writer = Task.Run(() =>
        {
            for (long value = 1; !stop.IsCancellationRequested; value++)
            {
                tally.Set(value, value * 2);
            }
        }, TestContext.Current.CancellationToken);

        for (var reading = 0; reading < 20_000; reading++)
        {
            var (done, total) = tally.Read();
            Assert.Equal(done * 2, total);
        }

        await stop.CancelAsync();
        await writer;
    }

    /// <summary>A status without a tally or a text is refused.</summary>
    [Fact]
    public void RefusesAMissingTallyOrText()
    {
        Assert.Throws<ArgumentException>(() => new LoadStatusPublisher((_, _) => { }, "Map.Loading", null, null, []));
        Assert.Throws<ArgumentException>(() => new LoadStatusPublisher((_, _) => { }, " ", null, null, [new LoadTally()]));
    }
}
