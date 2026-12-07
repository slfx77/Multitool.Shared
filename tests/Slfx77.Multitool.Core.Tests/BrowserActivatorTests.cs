// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Browsing;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks double-click handling: classification, the open step, latest-only opens and failures.</summary>
public sealed class BrowserActivatorTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    /// <summary>Levels enter, playable media plays, anything else and the current level do nothing.</summary>
    [Fact]
    public void ClassifiesEnterPlayAndNone()
    {
        var root = BrowseTestNode.Sample();
        using var activator = new BrowserActivator<BrowseTestNode>(BrowserLocationTests.Create(root),
            node => node.IsPlayable);
        Assert.Equal(BrowserActivation.Enter, activator.Classify(root.Find("Psx")));
        Assert.Equal(BrowserActivation.Enter, activator.Classify(root.Find("Archives/test.pkr")));
        Assert.Equal(BrowserActivation.Play, activator.Classify(root.Find("theme.wav")));
        Assert.Equal(BrowserActivation.None, activator.Classify(root.Find("top.txt")));
        Assert.Equal(BrowserActivation.None, activator.Classify(root));
        Assert.Equal(BrowserActivation.None, activator.Classify(BrowseTestNode.Sample().Find("Psx")));
    }

    /// <summary>Without an open step a folder is entered at once.</summary>
    [Fact]
    public async Task FolderIsEnteredWithoutOpenStep()
    {
        var root = BrowseTestNode.Sample();
        var location = BrowserLocationTests.Create(root);
        using var activator = new BrowserActivator<BrowseTestNode>(location, node => node.IsPlayable);
        Assert.Equal(BrowserActivationOutcome.Entered, await activator.ActivateAsync(root.Find("Psx")));
        Assert.Same(root.Find("Psx"), location.Current);
        Assert.Equal(BrowserActivationOutcome.None, await activator.ActivateAsync(root.Find("Psx/Ps1/bits.psx")));
        Assert.Equal(BrowserActivationOutcome.Play, await activator.ActivateAsync(root.Find("theme.wav")));
        Assert.Same(root.Find("Psx"), location.Current);
    }

    /// <summary>The open step runs before entering and is reported as Opening meanwhile.</summary>
    [Fact]
    public async Task OpenStepRunsBeforeEnter()
    {
        var root = BrowseTestNode.Sample();
        var archive = root.Find("Archives/Wad/CD.WAD");
        var location = BrowserLocationTests.Create(root);
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var activator = new BrowserActivator<BrowseTestNode>(location, node => node.IsPlayable,
            (_, _) => release.Task);
        var activation = activator.ActivateAsync(archive);
        Assert.Same(archive, activator.Opening);
        Assert.True(location.IsAtRoot);
        release.SetResult(true);
        Assert.Equal(BrowserActivationOutcome.Entered,
            await activation.WaitAsync(Timeout, TestContext.Current.CancellationToken));
        Assert.Same(archive, location.Current);
        Assert.Null(activator.Opening);
    }

    /// <summary>An open step that declines (a file with one member) leaves the level for the preview.</summary>
    [Fact]
    public async Task DeclinedOpenDoesNotEnter()
    {
        var root = BrowseTestNode.Sample();
        var location = BrowserLocationTests.Create(root);
        using var activator = new BrowserActivator<BrowseTestNode>(location, node => node.IsPlayable,
            (_, _) => Task.FromResult(false));
        Assert.Equal(BrowserActivationOutcome.Declined, await activator.ActivateAsync(root.Find("Archives/test.pkr")));
        Assert.True(location.IsAtRoot);
    }

    /// <summary>A newer activation cancels an older open, which then enters nothing.</summary>
    [Fact]
    public async Task NewerActivationSupersedesOpen()
    {
        var root = BrowseTestNode.Sample();
        var location = BrowserLocationTests.Create(root);
        var tokens = new List<CancellationToken>();
        using var activator = new BrowserActivator<BrowseTestNode>(location, node => node.IsPlayable,
            async (node, token) =>
            {
                tokens.Add(token);
                if (node.Name == "test.pkr")
                {
                    await Task.Delay(System.Threading.Timeout.Infinite, token);
                }

                return true;
            });
        var first = activator.ActivateAsync(root.Find("Archives/test.pkr"));
        var second = activator.ActivateAsync(root.Find("Psx"));
        Assert.Equal(BrowserActivationOutcome.Entered,
            await second.WaitAsync(Timeout, TestContext.Current.CancellationToken));
        Assert.Equal(BrowserActivationOutcome.Superseded,
            await first.WaitAsync(Timeout, TestContext.Current.CancellationToken));
        Assert.True(tokens[0].IsCancellationRequested);
        Assert.Same(root.Find("Psx"), location.Current);
    }

    /// <summary>Up during an open cancels it: the archive is not entered after the person left.</summary>
    [Fact]
    public async Task LocationChangeCancelsOpenInProgress()
    {
        var root = BrowseTestNode.Sample();
        var location = BrowserLocationTests.Create(root);
        location.Enter(root.Find("Archives"));
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var activator = new BrowserActivator<BrowseTestNode>(location, node => node.IsPlayable,
            (_, _) => release.Task);
        var activation = activator.ActivateAsync(root.Find("Archives/test.pkr"));
        Assert.Same(root.Find("Archives"), location.GoUp());
        Assert.Null(activator.Opening);
        release.SetResult(true);
        Assert.Equal(BrowserActivationOutcome.Superseded,
            await activation.WaitAsync(Timeout, TestContext.Current.CancellationToken));
        Assert.True(location.IsAtRoot);
    }

    /// <summary>Playing media cancels an open in progress, as the person's newest intent.</summary>
    [Fact]
    public async Task PlayCancelsOpenInProgress()
    {
        var root = BrowseTestNode.Sample();
        var location = BrowserLocationTests.Create(root);
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var activator = new BrowserActivator<BrowseTestNode>(location, node => node.IsPlayable,
            (_, _) => release.Task);
        var opening = activator.ActivateAsync(root.Find("Psx"));
        Assert.Equal(BrowserActivationOutcome.Play, await activator.ActivateAsync(root.Find("theme.wav")));
        release.SetResult(true);
        Assert.Equal(BrowserActivationOutcome.Superseded,
            await opening.WaitAsync(Timeout, TestContext.Current.CancellationToken));
        Assert.True(location.IsAtRoot);
    }

    /// <summary>The current open's failure reaches the caller; a superseded open's failure does not.</summary>
    [Fact]
    public async Task OnlyCurrentOpenFailuresPropagate()
    {
        var root = BrowseTestNode.Sample();
        var location = BrowserLocationTests.Create(root);
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var activator = new BrowserActivator<BrowseTestNode>(location, node => node.IsPlayable,
            async (_, _) =>
            {
                await release.Task;
                throw new InvalidOperationException("The archive is damaged.");
            });
        var superseded = activator.ActivateAsync(root.Find("Archives/test.pkr"));
        var current = activator.ActivateAsync(root.Find("Psx"));
        release.SetResult(true);
        Assert.Equal(BrowserActivationOutcome.Superseded,
            await superseded.WaitAsync(Timeout, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            current.WaitAsync(Timeout, TestContext.Current.CancellationToken));
        Assert.True(location.IsAtRoot);
        Assert.Null(activator.Opening);
    }

    /// <summary>Disposal cancels an open, stops following the location and refuses new activations.</summary>
    [Fact]
    public async Task DisposeCancelsOpenAndRefusesActivation()
    {
        var root = BrowseTestNode.Sample();
        var location = BrowserLocationTests.Create(root);
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var activator = new BrowserActivator<BrowseTestNode>(location, node => node.IsPlayable,
            (_, _) => release.Task);
        var opening = activator.ActivateAsync(root.Find("Psx"));
        activator.Dispose();
        release.SetResult(true);
        Assert.Equal(BrowserActivationOutcome.Superseded,
            await opening.WaitAsync(Timeout, TestContext.Current.CancellationToken));
        Assert.True(location.IsAtRoot);
        Assert.Throws<ObjectDisposedException>(() => { _ = activator.ActivateAsync(root.Find("Psx")); });
    }
}
