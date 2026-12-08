// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents.Hex;
using Slfx77.Multitool.Core.IO;

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>
///     One byte source the hex view shows, with everything that lives exactly as long as it: the page cache, the row
///     layout, the regions and their run planner, the regions factory's run and the work still reading it.
/// </summary>
/// <remarks>
///     <para>
///         The session owns the host's source from <see cref="HexView.SetSourceAsync" /> on and disposes it once, after
///         <see cref="DisposeAsync" /> drained the cache and awaited every tracked task (search scans and the regions
///         factory), so no read is in flight when the source closes. The page cache and a search scan read
///         <see cref="Source" /> directly and may overlap, since IByteSource allows concurrent reads; the cache keeps
///         its own reads in request order, and the view holds its page reads back while a scan runs over a
///         forward-only source, whose reads would make the scan replay.
///     </para>
///     <para>
///         <see cref="Retirement" /> is canceled when the session retires; the regions factory runs with it, so a set
///         built for a source the view no longer shows is canceled or dropped (BMT's source generation check). A failed
///         source disposal leaves the session retired but undisposed, and the next <see cref="DisposeAsync" /> tries
///         again, as AssetContentView retries its readers. Use on the view's UI thread, except where a member says
///         otherwise.
///     </para>
/// </remarks>
internal sealed class HexSourceSession : IAsyncDisposable
{
    private readonly CancellationTokenSource _retirement = new();
    private readonly List<Task> _tracked = [];
    private bool _hostRegions;
    private HexRunPlanner? _planner;
    private CancellationTokenRegistration _sourceRetired;
    private bool _sourceReleased;

    /// <summary>Takes ownership of a source and lays it out.</summary>
    /// <param name="source">The host's source; disposed by <see cref="DisposeAsync" />.</param>
    /// <param name="setup">The host's setup for it.</param>
    /// <exception cref="ArgumentNullException">The source or the setup is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The offset base plus the length does not fit in a long.
    /// </exception>
    public HexSourceSession(IByteSource source, HexViewSetup setup)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(setup);
        Layout = new HexRowLayout(source.Length, setup.OffsetBase);
        Source = source;
        Setup = setup;
        Cache = new ByteWindowCache(source);
    }

    /// <summary>
    ///     The host's source: what the page cache and a search scan read, and the identity
    ///     <see cref="HexView.SetRegions" /> is checked against.
    /// </summary>
    public IByteSource Source { get; }

    /// <summary>The host's setup for this source.</summary>
    public HexViewSetup Setup { get; }

    /// <summary>The bounded page cache over <see cref="Source" />.</summary>
    public ByteWindowCache Cache { get; }

    /// <summary>The source's rows, offset base and offset width.</summary>
    public HexRowLayout Layout { get; }

    /// <summary>
    ///     The regions that color the bytes, the legend and the minimap; empty until a host or the factory gives some.
    /// </summary>
    public HexRegionSet Regions { get; private set; } = HexRegionSet.Empty;

    /// <summary>Whether the setup's regions factory was started; it runs at most once per session.</summary>
    public bool RegionsStarted { get; private set; }

    /// <summary>Canceled when the session retires. May be read from any thread.</summary>
    public CancellationToken Retirement => _retirement.Token;

    /// <summary>Whether the session retired: the view no longer shows its source.</summary>
    public bool IsRetired { get; private set; }

    /// <summary>
    ///     The search state of this source; a scan of an earlier source can never change a later one's matches.
    /// </summary>
    public HexSearchController Search { get; } = new();

    /// <summary>
    ///     Replaces the regions with a host's set (HexView.SetRegions, such as coverage gaps that arrive later). A
    ///     host's set supersedes the factory: a factory that has not started never starts, and one that runs is
    ///     dropped.
    /// </summary>
    /// <param name="regions">The new set.</param>
    /// <returns>True when the set changed; false for the same set or a retired session.</returns>
    /// <exception cref="ArgumentNullException">The set is null.</exception>
    public bool SetRegions(HexRegionSet regions)
    {
        ArgumentNullException.ThrowIfNull(regions);
        RegionsStarted = true;
        _hostRegions = true;
        return Replace(regions);
    }

    /// <summary>Takes the factory's set unless a host's set arrived first.</summary>
    /// <param name="regions">The factory's result.</param>
    /// <returns>True when the set changed.</returns>
    /// <exception cref="ArgumentNullException">The set is null.</exception>
    public bool AcceptBuiltRegions(HexRegionSet regions)
    {
        ArgumentNullException.ThrowIfNull(regions);
        return !_hostRegions && Replace(regions);
    }

    /// <summary>The run planner for the current regions in a palette, built again only when either changed.</summary>
    /// <param name="palette">The view's current palette.</param>
    /// <returns>A planner; immutable, so it may be used off the UI thread.</returns>
    /// <exception cref="ArgumentNullException">The palette is null.</exception>
    public HexRunPlanner Planner(HexViewPalette palette)
    {
        ArgumentNullException.ThrowIfNull(palette);
        if (_planner is { } planner && ReferenceEquals(planner.Regions, Regions) &&
            ReferenceEquals(planner.Palette, palette))
        {
            return planner;
        }

        _planner = new HexRunPlanner(Regions, palette);
        return _planner;
    }

    /// <summary>
    ///     Starts the setup's regions factory on the thread pool, once, with <see cref="Retirement" /> as its token.
    /// </summary>
    /// <returns>
    ///     The factory's task, or null when there is no factory, it already started or the session retired.
    /// </returns>
    public Task<HexRegionSet>? StartRegions()
    {
        if (IsRetired || RegionsStarted || Setup.Regions is not { } factory)
        {
            return null;
        }

        RegionsStarted = true;
        var token = _retirement.Token;
        var build = Task.Run(async () => await factory(token).ConfigureAwait(false), token);
        Track(build);
        return build;
    }

    /// <summary>
    ///     Keeps a task that reads <see cref="Source" />, so disposal waits for it before closing the source.
    /// </summary>
    /// <param name="task">A search scan or another read.</param>
    /// <exception cref="ArgumentNullException">The task is null.</exception>
    public void Track(Task task)
    {
        ArgumentNullException.ThrowIfNull(task);
        _tracked.RemoveAll(static pending => pending.IsCompleted);
        _tracked.Add(task);
    }

    /// <summary>
    ///     Calls back when the host's source retires on its own (a dump closed, a browser snapshot replaced).
    /// </summary>
    /// <param name="callback">Runs on the thread that cancels the source; it must post to the UI thread itself.</param>
    /// <exception cref="ArgumentNullException">The callback is null.</exception>
    public void OnSourceRetired(Action callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        _sourceRetired.Dispose();
        _sourceRetired = IsRetired ? default : Source.SourceCancellation.Register(callback);
    }

    /// <summary>
    ///     Stops the session's work: cancels <see cref="Retirement" /> and the source callback. Idempotent.
    /// </summary>
    public void Retire()
    {
        if (IsRetired)
        {
            return;
        }

        IsRetired = true;
        _sourceRetired.Dispose();
        _sourceRetired = default;
        _retirement.Cancel();
    }

    /// <summary>
    ///     Retires, waits for the cache and every tracked task, then disposes the host's source once. A failure leaves
    ///     the session undisposed so a later call tries the disposal again.
    /// </summary>
    /// <returns>A task that completes when the source is disposed.</returns>
    /// <exception cref="Exception">The source's own disposal failed; calling again retries it.</exception>
    public async ValueTask DisposeAsync()
    {
        Retire();
        await Cache.DrainAsync().ConfigureAwait(true);
        foreach (var task in _tracked.ToArray())
        {
            try
            {
                await task.ConfigureAwait(true);
            }
            catch (Exception)
            {
                /* The view already reported or deliberately dropped this task's failure. */
            }
        }

        _tracked.Clear();
        if (!_sourceReleased)
        {
            await Source.DisposeAsync().ConfigureAwait(true);
            _sourceReleased = true;
            _retirement.Dispose();
        }
    }

    /// <summary>Takes a new set and forgets the planner built for the old one.</summary>
    private bool Replace(HexRegionSet regions)
    {
        if (IsRetired || ReferenceEquals(regions, Regions))
        {
            return false;
        }

        Regions = regions;
        _planner = null;
        return true;
    }
}
