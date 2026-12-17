// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

namespace Slfx77.Multitool.Core.Navigation;

/// <summary>
///     Publication authority for the navigations of one record document (in BMT, Explore &gt; Data and the recovery
///     document): record links, Back and Forward, a page's way back and the cross-tab views. A continuation may publish
///     only while its ticket is the latest request under the current source; every continuation asks after each wait
///     and immediately before each publication.
/// </summary>
/// <remarks>
///     Used on the owning UI thread only. No clock, no timer, no static state. A source replacement, a reset and a
///     load-order change call <see cref="RenewSource" />; a newer request (<see cref="Begin" />) or a direct user
///     selection (<see cref="Supersede" />) retires every older ticket of the same document. The source generation is
///     also the guard of the document's tree populates (a populate begun under an older source publishes nothing).
/// </remarks>
public sealed class RecordNavigationAuthority
{
    private long _sequence;
    private long _sourceGeneration;

    /// <summary>The current source generation; stamped on history entries and read by the tree populates.</summary>
    public long SourceGeneration => _sourceGeneration;

    /// <summary>
    ///     The ticket of the latest request (sequence 0 before the first request, which never publishes).
    /// </summary>
    public RecordNavigationTicket Latest => new(_sourceGeneration, _sequence);

    /// <summary>Starts a request; every older ticket of this document loses its authority.</summary>
    /// <returns>The new request's ticket.</returns>
    public RecordNavigationTicket Begin()
    {
        _sequence++;
        return Latest;
    }

    /// <summary>Retires every older ticket without starting a request (a direct selection by the user).</summary>
    public void Supersede()
    {
        _sequence++;
    }

    /// <summary>
    ///     Retires every ticket issued under the current source; called before the source starts to change.
    /// </summary>
    public void RenewSource()
    {
        _sourceGeneration++;
    }

    /// <summary>
    ///     Whether the ticket was issued under the current source (a newer request does not change this).
    /// </summary>
    /// <param name="ticket">The ticket captured when the request started.</param>
    /// <returns>True when no source replacement, reset or load-order change happened since.</returns>
    public bool IsSourceCurrent(RecordNavigationTicket ticket)
    {
        return ticket.Sequence != 0 && ticket.SourceGeneration == _sourceGeneration;
    }

    /// <summary>Whether the request may still publish: same source and no newer request.</summary>
    /// <param name="ticket">The ticket captured when the request started.</param>
    /// <returns>True only for the latest request under the current source.</returns>
    public bool MayPublish(RecordNavigationTicket ticket)
    {
        return IsSourceCurrent(ticket) && ticket.Sequence == _sequence;
    }
}
