// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>A named application cover that can be chosen in the world viewer's scene pane.</summary>
public sealed class WorldSceneCoverMode
{
    /// <summary>Creates a cover choice with a localized caption and per-entry availability.</summary>
    /// <param name="caption">Reads the current caption whenever the language changes.</param>
    /// <param name="isOfferedFor">Determines whether the choice appears for an entry with a scene.</param>
    /// <param name="offersSplit">Whether the choice can also be shown beside the map.</param>
    /// <param name="canChoose">Optional veto checked only when committing a cover choice.</param>
    public WorldSceneCoverMode(Func<string> caption, Func<WorldEntry, bool> isOfferedFor, bool offersSplit,
        Func<WorldEntry, bool>? canChoose = null)
    {
        ArgumentNullException.ThrowIfNull(caption);
        ArgumentNullException.ThrowIfNull(isOfferedFor);
        Caption = caption;
        IsOfferedFor = isOfferedFor;
        OffersSplit = offersSplit;
        CanChoose = canChoose;
    }

    /// <summary>Gets the function that reads the localized caption.</summary>
    public Func<string> Caption { get; }

    /// <summary>Gets the predicate controlling the presence of the cover items.</summary>
    public Func<WorldEntry, bool> IsOfferedFor { get; }

    /// <summary>Gets whether a split cover item is available on entries supporting both views.</summary>
    public bool OffersSplit { get; }

    /// <summary>Gets the optional veto checked when choosing the cover.</summary>
    public Func<WorldEntry, bool>? CanChoose { get; }
}
