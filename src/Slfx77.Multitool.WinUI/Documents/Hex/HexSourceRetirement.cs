// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>
///     The sources the hex view no longer shows and has not yet disposed, kept until their disposal succeeds, as
///     AssetContentView keeps its retired readers.
/// </summary>
/// <remarks>
///     A session whose disposal fails stays here, its failure is reported, and the next <see cref="DisposeAllAsync" />
///     (the next source, clear or the view's disposal) tries again. Calls are serialized by the view's replacement
///     chain. Use on the view's UI thread.
/// </remarks>
internal sealed class HexSourceRetirement
{
    private readonly Action<Exception> _report;
    private readonly HashSet<HexSourceSession> _sessions = [];

    /// <summary>Creates an empty set that reports each failed disposal.</summary>
    /// <param name="report">Receives every disposal failure; it must not throw.</param>
    /// <exception cref="ArgumentNullException">The callback is null.</exception>
    public HexSourceRetirement(Action<Exception> report)
    {
        ArgumentNullException.ThrowIfNull(report);
        _report = report;
    }

    /// <summary>How many sessions wait for disposal.</summary>
    public int Count => _sessions.Count;

    /// <summary>Retires a session and keeps it until it is disposed.</summary>
    /// <param name="session">The session the view stops showing.</param>
    /// <exception cref="ArgumentNullException">The session is null.</exception>
    public void Add(HexSourceSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        session.Retire();
        _sessions.Add(session);
    }

    /// <summary>Disposes every kept session, keeping each one whose disposal failed.</summary>
    /// <returns>A task that completes when every session is disposed.</returns>
    /// <exception cref="AggregateException">
    ///     One or more disposals failed; each was reported and will be retried.
    /// </exception>
    public async Task DisposeAllAsync()
    {
        List<Exception>? failures = null;
        foreach (var session in _sessions.ToArray())
        {
            try
            {
                await session.DisposeAsync();
                _sessions.Remove(session);
            }
            catch (Exception error)
            {
                (failures ??= []).Add(error);
                _report(error);
            }
        }

        if (failures is not null)
        {
            throw new AggregateException("Hex view sources could not finish retirement.", failures);
        }
    }

    /// <summary>Waits for a task whose failure its own caller already received.</summary>
    /// <param name="task">A replacement, render or search task.</param>
    /// <returns>A task that completes when the given one does; it never faults.</returns>
    public static async Task DrainAsync(Task task)
    {
        ArgumentNullException.ThrowIfNull(task);
        try
        {
            await task;
        }
        catch (Exception)
        {
            /* Reported where it happened; retired sources are retried by the next disposal. */
        }
    }
}
