// SPDX-License-Identifier: 0BSD

using System.Collections.Concurrent;
using Slfx77.Multitool.Core.Browsing;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks the one-visible-surface preview switch: visibility, retirement, latest-only preparation and failures.</summary>
public sealed class PreviewSurfaceSwitchTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    private readonly ConcurrentQueue<Exception> _failures = new();
    private readonly ConcurrentQueue<string> _log = new();

    /// <summary>A registered surface is hidden at once and nothing is current.</summary>
    [Fact]
    public async Task AddedSurfacesStartHidden()
    {
        await using var preview = Create(out var image, out var text);
        Assert.False(image.Visible);
        Assert.False(text.Visible);
        Assert.Null(preview.Current);
    }

    /// <summary>Showing a surface makes it the only visible one and runs its preparation.</summary>
    [Fact]
    public async Task ShowMakesOneSurfaceVisible()
    {
        await using var preview = Create(out var image, out var text);
        var prepared = 0;
        await Show(preview, "text", _ =>
        {
            prepared++;
            return Task.CompletedTask;
        });
        Assert.Equal("text", preview.Current);
        Assert.True(text.Visible);
        Assert.False(image.Visible);
        Assert.Equal(1, prepared);
        Assert.Empty(_failures);
    }

    /// <summary>Changing surface retires the previous one once, before hiding it and showing the next.</summary>
    [Fact]
    public async Task SwitchingRetiresPreviousSurfaceOnce()
    {
        await using var preview = Create(out var image, out var text);
        await Show(preview, "image", _ => Task.CompletedTask);
        await Show(preview, "text", _ => Task.CompletedTask);
        await Show(preview, "image", _ => Task.CompletedTask);
        Assert.Equal(1, text.Retired);
        Assert.Equal(1, image.Retired);
        Assert.True(image.Visible);
        Assert.False(text.Visible);
        var log = _log.ToArray();
        var retire = Array.IndexOf(log, "retire:image");
        Assert.True(retire >= 0);
        Assert.Equal("hide:image", log[retire + 1]);
        Assert.Equal("show:text", log[retire + 2]);
    }

    /// <summary>A new item on the visible surface is prepared without retiring or hiding the surface.</summary>
    [Fact]
    public async Task SameSurfaceIsNotRetired()
    {
        await using var preview = Create(out var image, out _);
        var prepared = 0;
        await Show(preview, "image", _ =>
        {
            prepared++;
            return Task.CompletedTask;
        });
        await Show(preview, "image", _ =>
        {
            prepared++;
            return Task.CompletedTask;
        });
        Assert.Equal(2, prepared);
        Assert.Equal(0, image.Retired);
        Assert.True(image.Visible);
        Assert.Single(_log, entry => entry == "show:image");
        // The only hide is the one registration makes.
        Assert.Single(_log, entry => entry == "hide:image");
    }

    /// <summary>A newer show cancels an older preparation still running; only the newer item ends up shown.</summary>
    [Fact]
    public async Task NewerShowCancelsOlderPreparation()
    {
        await using var preview = Create(out var image, out var text);
        var started = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = preview.ShowAsync("image", async token =>
        {
            started.SetResult(token);
            await Task.Delay(System.Threading.Timeout.Infinite, token);
        });
        var firstToken = await started.Task.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        var second = preview.ShowAsync("text", _ => Task.CompletedTask);
        await second.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        await first.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        Assert.True(firstToken.IsCancellationRequested);
        Assert.Equal("text", preview.Current);
        Assert.True(text.Visible);
        Assert.False(image.Visible);
        Assert.Equal(1, image.Retired);
        Assert.Empty(_failures);
    }

    /// <summary>Clear retires and hides the visible surface and cancels the shown item's token, the playback teardown hook.</summary>
    [Fact]
    public async Task ClearHidesAndRetiresCurrent()
    {
        await using var preview = Create(out var image, out _);
        var shown = CancellationToken.None;
        await Show(preview, "image", token =>
        {
            shown = token;
            return Task.CompletedTask;
        });
        Assert.False(shown.IsCancellationRequested);
        await preview.ClearAsync().WaitAsync(Timeout, TestContext.Current.CancellationToken);
        Assert.Null(preview.Current);
        Assert.False(image.Visible);
        Assert.Equal(1, image.Retired);
        Assert.True(shown.IsCancellationRequested);
    }

    /// <summary>A failing current preparation is reported once through Failed; the request itself completes.</summary>
    [Fact]
    public async Task PreparationFailureRaisesFailed()
    {
        await using var preview = Create(out var image, out _);
        var failure = new InvalidDataException("The texture header is truncated.");
        await Show(preview, "image", _ => throw failure);
        Assert.Same(failure, Assert.Single(_failures));
        Assert.Equal("image", preview.Current);
        Assert.True(image.Visible);
    }

    /// <summary>A failing retirement is reported and the switch still hides the old surface and shows the new one.</summary>
    [Fact]
    public async Task RetirementFailureIsReportedAndSwitchContinues()
    {
        await using var preview = Create(out var image, out var text);
        image.FailRetire = true;
        await Show(preview, "image", _ => Task.CompletedTask);
        await Show(preview, "text", _ => Task.CompletedTask);
        Assert.IsType<InvalidOperationException>(Assert.Single(_failures));
        Assert.False(image.Visible);
        Assert.True(text.Visible);
        Assert.Equal("text", preview.Current);
    }

    /// <summary>Disposal retires and hides the visible surface and refuses further use.</summary>
    [Fact]
    public async Task DisposeRetiresCurrentAndRefusesUse()
    {
        var preview = Create(out var image, out _);
        await Show(preview, "image", _ => Task.CompletedTask);
        await preview.DisposeAsync();
        Assert.False(image.Visible);
        Assert.Equal(1, image.Retired);
        Assert.Null(preview.Current);
        Assert.Throws<ObjectDisposedException>(() => { _ = preview.ShowAsync("image", _ => Task.CompletedTask); });
        Assert.Throws<ObjectDisposedException>(() => preview.Add("other", new TestSurface("other", _log)));
    }

    /// <summary>Unknown identifiers, duplicate identifiers and a surface registered twice are refused.</summary>
    [Fact]
    public async Task InvalidRegistrationsAndRequestsAreRejected()
    {
        await using var preview = Create(out var image, out _);
        Assert.Throws<ArgumentException>(() => preview.Add("image", new TestSurface("again", _log)));
        Assert.Throws<ArgumentException>(() => preview.Add("copy", image));
        Assert.Throws<ArgumentException>(() => { _ = preview.ShowAsync("missing", _ => Task.CompletedTask); });
        Assert.Null(preview.Current);
    }

    /// <summary>Creates a switch with an image and a text surface, both visible before registration.</summary>
    /// <param name="image">The image surface.</param>
    /// <param name="text">The text surface.</param>
    /// <returns>The switch, reporting failures into this test's queue.</returns>
    private PreviewSurfaceSwitch<TestSurface> Create(out TestSurface image, out TestSurface text)
    {
        var preview = new PreviewSurfaceSwitch<TestSurface>((surface, visible) => surface.SetVisible(visible));
        preview.Failed += (_, exception) => _failures.Enqueue(exception);
        image = new TestSurface("image", _log);
        text = new TestSurface("text", _log);
        preview.Add("image", image, image.RetireAsync);
        preview.Add("text", text, text.RetireAsync);
        return preview;
    }

    /// <summary>Shows an item and waits for the request with a bounded timeout.</summary>
    /// <param name="preview">The switch.</param>
    /// <param name="id">The surface.</param>
    /// <param name="prepare">The preparation.</param>
    /// <returns>Completion of the request.</returns>
    private static Task Show(PreviewSurfaceSwitch<TestSurface> preview, string id,
        Func<CancellationToken, Task> prepare) =>
        preview.ShowAsync(id, prepare).WaitAsync(Timeout, TestContext.Current.CancellationToken);

    /// <summary>A surface that records visibility changes and retirements.</summary>
    /// <param name="name">Its name in the log.</param>
    /// <param name="log">The shared event log.</param>
    private sealed class TestSurface(string name, ConcurrentQueue<string> log)
    {
        /// <summary>Whether the surface is shown; true before registration hides it.</summary>
        public bool Visible { get; private set; } = true;

        /// <summary>How often the surface was retired.</summary>
        public int Retired { get; private set; }

        /// <summary>Whether retirement throws after counting.</summary>
        public bool FailRetire { get; set; }

        /// <summary>Records a visibility change.</summary>
        /// <param name="visible">The new state.</param>
        public void SetVisible(bool visible)
        {
            Visible = visible;
            log.Enqueue((visible ? "show:" : "hide:") + name);
        }

        /// <summary>Records a retirement, failing when asked to.</summary>
        /// <returns>A completed retirement.</returns>
        /// <exception cref="InvalidOperationException">Retirement was set to fail.</exception>
        public ValueTask RetireAsync()
        {
            Retired++;
            log.Enqueue("retire:" + name);
            if (FailRetire)
            {
                throw new InvalidOperationException("The player did not stop.");
            }

            return ValueTask.CompletedTask;
        }
    }
}
