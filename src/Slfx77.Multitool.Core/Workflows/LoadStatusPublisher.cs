// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Workflows;

/// <summary>Turns a loader's tallies into the window's status text, only when a count has changed.</summary>
/// <remarks>
///     The window calls <see cref="Tick" /> on its own thread a few times a second. The status text is a
///     resource whose arguments are each tally's done and total counts in order: {0} and {1} for the
///     first tally, {2} and {3} for the second, and so on.
/// </remarks>
public sealed class LoadStatusPublisher
{
    private readonly string _key;
    private readonly long[] _last;
    private readonly string? _pendingKey;
    private readonly WindowProgressScope? _progress;
    private readonly Action<string, object?[]> _setStatus;
    private readonly LoadTally[] _tallies;
    private bool? _counting;
    private bool _finished;
    private bool _published;

    /// <summary>Creates the publisher; nothing is shown until the first <see cref="Tick" />.</summary>
    /// <param name="setStatus">Shows a resource text with its arguments in the window's status line.</param>
    /// <param name="key">The resource shown while the load runs.</param>
    /// <param name="pendingKey">
    ///     A resource without arguments shown while no tally has a total yet, for a load that cannot
    ///     count its work from the start; null shows the counts from the start.
    /// </param>
    /// <param name="progress">A progress display to move along with the counts, or null for text only.</param>
    /// <param name="tallies">The loader's counts, in the order the text names them.</param>
    /// <exception cref="ArgumentNullException">The status writer, key or tallies are null.</exception>
    /// <exception cref="ArgumentException">A key is blank, or there is no tally.</exception>
    public LoadStatusPublisher(Action<string, object?[]> setStatus, string key, string? pendingKey,
        WindowProgressScope? progress, IReadOnlyList<LoadTally> tallies)
    {
        ArgumentNullException.ThrowIfNull(setStatus);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if (pendingKey is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(pendingKey);
        }

        ArgumentNullException.ThrowIfNull(tallies);
        if (tallies.Count == 0 || tallies.Any(tally => tally is null))
        {
            throw new ArgumentException("A load status needs at least one tally.", nameof(tallies));
        }

        _setStatus = setStatus;
        _key = key;
        _pendingKey = pendingKey;
        _progress = progress;
        _tallies = [.. tallies];
        _last = new long[_tallies.Length * 2];
    }

    /// <summary>Reads the tallies and shows them when a count has changed since the last reading.</summary>
    /// <returns>Whether the status text was written.</returns>
    public bool Tick()
    {
        if (_finished)
        {
            return false;
        }

        var changed = Read();
        var counting = _pendingKey is null || Counted();
        if (counting ? !changed && _counting == true : _counting == false)
        {
            return false;
        }

        if (!counting)
        {
            _progress?.SetIndeterminate(true);
            _setStatus(_pendingKey!, []);
        }
        else
        {
            if (_pendingKey is not null && _counting != true)
            {
                _progress?.SetIndeterminate(false);
            }

            _progress?.Report(Fraction());
            _setStatus(_key, Arguments());
        }

        _counting = counting;
        return true;
    }

    /// <summary>Shows the final counts under another text and stops reading.</summary>
    /// <param name="key">The resource shown once the load has settled; it gets the same arguments.</param>
    /// <param name="uncountedKey">
    ///     A resource without arguments shown instead when no tally ever got a total, so a load that
    ///     could not count its work does not end on "0 of 0"; null always shows <paramref name="key" />.
    /// </param>
    /// <exception cref="ArgumentException">A key is blank.</exception>
    public void Finish(string key, string? uncountedKey = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if (uncountedKey is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(uncountedKey);
        }

        if (_finished)
        {
            return;
        }

        Read();
        _finished = true;
        if (uncountedKey is not null && !Counted())
        {
            _setStatus(uncountedKey, []);
        }
        else
        {
            _setStatus(key, Arguments());
        }
    }

    /// <summary>Stops reading without changing the status text.</summary>
    public void Stop() => _finished = true;

    private bool Read()
    {
        var changed = !_published;
        for (var index = 0; index < _tallies.Length; index++)
        {
            var (done, total) = _tallies[index].Read();
            changed |= _last[index * 2] != done || _last[index * 2 + 1] != total;
            _last[index * 2] = done;
            _last[index * 2 + 1] = total;
        }

        _published = true;
        return changed;
    }

    /// <summary>Whether any tally has a total in the last reading.</summary>
    private bool Counted()
    {
        for (var index = 0; index < _tallies.Length; index++)
        {
            if (_last[index * 2 + 1] > 0)
            {
                return true;
            }
        }

        return false;
    }

    private object?[] Arguments()
    {
        var arguments = new object?[_last.Length];
        for (var index = 0; index < _last.Length; index++)
        {
            arguments[index] = _last[index];
        }

        return arguments;
    }

    /// <summary>The mean of the tallies' own fractions, so a few cells and many models weigh the same.</summary>
    private double Fraction()
    {
        double sum = 0;
        var counted = 0;
        for (var index = 0; index < _tallies.Length; index++)
        {
            var total = _last[index * 2 + 1];
            if (total > 0)
            {
                sum += Math.Clamp((double)_last[index * 2] / total, 0.0, 1.0);
                counted++;
            }
        }

        return counted == 0 ? 0.0 : sum / counted;
    }
}
