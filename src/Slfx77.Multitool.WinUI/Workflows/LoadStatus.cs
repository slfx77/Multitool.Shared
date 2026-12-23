// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Dispatching;
using Slfx77.Multitool.Core.Workflows;

namespace Slfx77.Multitool.WinUI.Workflows;

/// <summary>Shows a loader's tallies in the window's status line while the load runs.</summary>
/// <remarks>
///     The loader adds to its <see cref="LoadTally" /> counts from any thread and posts nothing. This
///     reads them on the window's thread five times a second and writes the status text only when a
///     count has changed, so a load of any size costs the window at most five short updates a second.
/// </remarks>
public sealed class LoadStatus : IDisposable
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(200);
    private readonly LoadStatusPublisher _publisher;
    private DispatcherQueueTimer? _timer;

    private LoadStatus(LoadStatusPublisher publisher, DispatcherQueue queue)
    {
        _publisher = publisher;
        _timer = queue.CreateTimer();
        _timer.Interval = Interval;
        _timer.IsRepeating = true;
        _timer.Tick += OnTick;
        _publisher.Tick();
        _timer.Start();
    }

    /// <summary>Starts showing the tallies; call it on the window's thread before the load starts.</summary>
    /// <param name="services">The window's services; its status line shows the text.</param>
    /// <param name="key">
    ///     The resource shown while loading. Its arguments are each tally's done and total counts in
    ///     order, for example "Loading map: {0:N0} of {1:N0} cells, {2:N0} of {3:N0} models".
    /// </param>
    /// <param name="progress">A progress display to move along with the counts, or null for text only.</param>
    /// <param name="tallies">The loader's counts, in the order the text names them.</param>
    /// <returns>The display; finish or dispose it on the window's thread when the load ends.</returns>
    /// <exception cref="ArgumentNullException">The services, key or tallies are null.</exception>
    /// <exception cref="ArgumentException">The key is blank, or there is no tally.</exception>
    /// <exception cref="InvalidOperationException">The call is not on a window's thread.</exception>
    public static LoadStatus Begin(IWindowWorkflowServices services, string key, WindowProgressScope? progress,
        params LoadTally[] tallies)
    {
        return Begin(services, key, null, progress, tallies);
    }

    /// <summary>Starts showing the tallies of a load that cannot count its work from the start.</summary>
    /// <param name="services">The window's services; its status line shows the text.</param>
    /// <param name="key">The resource shown once a tally has a total, with the counts as its arguments.</param>
    /// <param name="pendingKey">
    ///     A resource without arguments, for example "Reading the model", shown while no tally has a
    ///     total yet; a progress display runs without a measure meanwhile. Null shows the counts from the start.
    /// </param>
    /// <param name="progress">A progress display to move along with the counts, or null for text only.</param>
    /// <param name="tallies">The loader's counts, in the order the text names them.</param>
    /// <returns>The display; finish or dispose it on the window's thread when the load ends.</returns>
    /// <exception cref="ArgumentNullException">The services, key or tallies are null.</exception>
    /// <exception cref="ArgumentException">A key is blank, or there is no tally.</exception>
    /// <exception cref="InvalidOperationException">The call is not on a window's thread.</exception>
    public static LoadStatus Begin(IWindowWorkflowServices services, string key, string? pendingKey,
        WindowProgressScope? progress, params LoadTally[] tallies)
    {
        ArgumentNullException.ThrowIfNull(services);
        var queue = DispatcherQueue.GetForCurrentThread() ??
                    throw new InvalidOperationException("A load status starts on the window's thread.");
        return new LoadStatus(
            new LoadStatusPublisher(services.SetStatusResource, key, pendingKey, progress, tallies), queue);
    }

    /// <summary>Shows the final counts under another text, so the view can be seen to have settled.</summary>
    /// <param name="key">The resource shown once loaded; it gets the same arguments as the loading text.</param>
    /// <param name="uncountedKey">
    ///     A resource without arguments shown instead when no tally ever got a total; null always shows
    ///     <paramref name="key" />.
    /// </param>
    /// <exception cref="ArgumentException">A key is blank.</exception>
    public void Finish(string key, string? uncountedKey = null)
    {
        StopTimer();
        _publisher.Finish(key, uncountedKey);
    }

    /// <summary>Stops reading the tallies and leaves the status text as it is.</summary>
    public void Dispose()
    {
        StopTimer();
        _publisher.Stop();
    }

    private void OnTick(DispatcherQueueTimer sender, object args) => _publisher.Tick();

    private void StopTimer()
    {
        if (_timer is not { } timer)
        {
            return;
        }

        _timer = null;
        timer.Stop();
        timer.Tick -= OnTick;
    }
}
