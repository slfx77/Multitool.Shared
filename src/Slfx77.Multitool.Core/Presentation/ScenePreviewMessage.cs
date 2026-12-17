// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>
///     What a scene preview says about its picture: why there is none, which parts it leaves out, or that one is on its
///     way.
/// </summary>
/// <remarks>
///     <para>
///         The texts are the host's, already in the window's display language; the preview shows them as given and
///         adds only its own captions. <see cref="Summary" /> is one short sentence. <see cref="Reason" /> says why
///         and may hold several lines. <see cref="NotDrawn" /> names each part the picture leaves out because its
///         behaviour is not understood, one entry per part, in the host's order. <see cref="IsLoading" /> shows a
///         progress ring beside the summary.
///     </para>
///     <para>
///         Immutable: the list is copied. Two messages are equal when every text, every entry in order and the
///         loading state are equal, so a host may set the same message again without the preview showing a change.
///         No WinUI type is used, so a host's messages are tested without a window.
///     </para>
/// </remarks>
public sealed record ScenePreviewMessage
{
    /// <summary>Creates a message.</summary>
    /// <param name="summary">One short sentence; required.</param>
    /// <param name="reason">Why, or null; a blank reason counts as none.</param>
    /// <param name="notDrawn">The parts left out, or null for none; each entry is required.</param>
    /// <param name="isLoading">Whether a picture is on its way.</param>
    /// <exception cref="ArgumentException">The summary or an entry is null, empty or whitespace.</exception>
    public ScenePreviewMessage(string summary, string? reason = null, IEnumerable<string>? notDrawn = null,
        bool isLoading = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(summary);
        var parts = new List<string>();
        if (notDrawn is not null)
        {
            foreach (var part in notDrawn)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(part, nameof(notDrawn));
                parts.Add(part);
            }
        }

        Summary = summary;
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason;
        NotDrawn = parts.AsReadOnly();
        IsLoading = isLoading;
    }

    /// <summary>Gets the one short sentence the message leads with.</summary>
    public string Summary { get; }

    /// <summary>Gets why, possibly over several lines, or null.</summary>
    public string? Reason { get; }

    /// <summary>Gets the parts the picture leaves out, one entry per part; empty when none are named.</summary>
    public IReadOnlyList<string> NotDrawn { get; }

    /// <summary>Gets whether a picture is on its way.</summary>
    public bool IsLoading { get; }

    /// <summary>Compares every text, the parts in order and the loading state.</summary>
    /// <param name="other">The other message.</param>
    /// <returns>True when both say the same.</returns>
    public bool Equals(ScenePreviewMessage? other)
    {
        return other is not null && string.Equals(Summary, other.Summary, StringComparison.Ordinal) &&
               string.Equals(Reason, other.Reason, StringComparison.Ordinal) && IsLoading == other.IsLoading &&
               NotDrawn.SequenceEqual(other.NotDrawn, StringComparer.Ordinal);
    }

    /// <summary>Combines the texts, the parts and the loading state.</summary>
    /// <returns>A hash consistent with <see cref="Equals(ScenePreviewMessage?)" />.</returns>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Summary, StringComparer.Ordinal);
        hash.Add(Reason, StringComparer.Ordinal);
        hash.Add(IsLoading);
        foreach (var part in NotDrawn)
        {
            hash.Add(part, StringComparer.Ordinal);
        }

        return hash.ToHashCode();
    }
}
