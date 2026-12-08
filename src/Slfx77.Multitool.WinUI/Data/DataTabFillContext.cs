// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Dispatching;
using Slfx77.Multitool.Core.Documents;

namespace Slfx77.Multitool.WinUI.Data;

/// <summary>
///     What a Data tab's fill is given: its cancellation, and the tab's placeholder while the fill runs, for a status
///     line, a progress and an empty result.
/// </summary>
/// <remarks>
///     <para>
///         BMT's tabs report through their placeholders while they fill: Records shows its parse progress and status,
///         and Actors says "Scanning NPC records" and then, for a game without actors, "This game has no actor table."
///         <see cref="SetStatus" /> and <see cref="ReportProgress" /> show such reports in the host's placeholder;
///         <see cref="MarkEmpty" /> leaves the placeholder up with a message once the fill returns.
///     </para>
///     <para>
///         The methods may be called from any thread; status and progress apply on the host's UI thread. Once the fill
///         has ended, has been cancelled or has been replaced, they change nothing, so a late report never reaches the
///         tab of a newer fill.
///     </para>
/// </remarks>
public sealed class DataTabFillContext
{
    private readonly Action _changed;
    private readonly DispatcherQueue _dispatcher;
    private readonly DataTabPage _page;
    private DocumentText? _empty;

    /// <summary>Creates the context of one fill of one tab.</summary>
    /// <param name="key">The tab's key.</param>
    /// <param name="token">The fill's cancellation.</param>
    /// <param name="page">The tab, whose current fill this context must be for its reports to apply.</param>
    /// <param name="dispatcher">The host's UI thread.</param>
    /// <param name="changed">Shows the tab again after a report applied.</param>
    internal DataTabFillContext(string key, CancellationToken token, DataTabPage page, DispatcherQueue dispatcher,
        Action changed)
    {
        Key = key;
        Token = token;
        _page = page;
        _dispatcher = dispatcher;
        _changed = changed;
    }

    /// <summary>The tab's key.</summary>
    public string Key { get; }

    /// <summary>Cancelled when the tab leaves the strip, or the tab or the source is reset; the fill then stops.</summary>
    public CancellationToken Token { get; }

    /// <summary>The message given to <see cref="MarkEmpty" />, or null.</summary>
    internal DocumentText? EmptyMessage => Volatile.Read(ref _empty);

    /// <summary>Shows a status in the placeholder while the fill runs, such as "Scanning NPC records".</summary>
    /// <param name="status">The status: a resource of the window's catalog, or raw text; null for the Shared loading text.</param>
    public void SetStatus(DocumentText? status)
    {
        Post(() => _page.FillStatus = status);
    }

    /// <summary>Shows how far the fill has come on the placeholder's progress bar.</summary>
    /// <param name="fraction">From 0 to 1; null for a fill that cannot tell, which the bar shows as running.</param>
    /// <exception cref="ArgumentOutOfRangeException">The fraction is not a number from 0 to 1.</exception>
    public void ReportProgress(double? fraction)
    {
        if (fraction is { } value && !(value is >= 0 and <= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(fraction), fraction, "A fill's progress is from 0 to 1.");
        }

        Post(() => _page.FillProgress = fraction);
    }

    /// <summary>
    ///     Says the source has nothing for this tab. Once the fill returns, the tab is filled for this source and shows
    ///     this message in its placeholder instead of its content, such as "This game has no actor table."
    /// </summary>
    /// <param name="message">The message: a resource of the window's catalog, or raw text.</param>
    /// <exception cref="ArgumentNullException">The message is null.</exception>
    /// <remarks>Call it before the fill returns. A fill that throws afterwards still fails; the message is then dropped.</remarks>
    public void MarkEmpty(DocumentText message)
    {
        ArgumentNullException.ThrowIfNull(message);
        Volatile.Write(ref _empty, message);
    }

    /// <summary>Applies a report on the UI thread, now or queued.</summary>
    /// <param name="apply">The change to the tab's fill presentation.</param>
    private void Post(Action apply)
    {
        if (_dispatcher.HasThreadAccess)
        {
            Apply(apply);
            return;
        }

        _dispatcher.TryEnqueue(() => Apply(apply));
    }

    /// <summary>Applies a report while this is still the tab's current fill, then shows the tab again.</summary>
    /// <param name="apply">The change to the tab's fill presentation.</param>
    private void Apply(Action apply)
    {
        if (Token.IsCancellationRequested || !ReferenceEquals(_page.CurrentFill, this))
        {
            return;
        }

        apply();
        _changed();
    }
}
