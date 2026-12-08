// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

namespace Slfx77.Multitool.Core.Navigation;

/// <summary>
///     The record document whose Back and Forward history the window's title-bar buttons operate, as BMT's Explore &gt;
///     Data document does. The owner decides when it holds record navigation: BMT holds it only while the Data pane is
///     the shell's settled presentation, never by a fixed destination name.
/// </summary>
/// <remarks>
///     Read and called on the window's UI thread. The shell reads all three states whenever
///     <see cref="HistoryChanged" /> is raised, shows the buttons only while <see cref="OwnsRecordNavigation" /> is true,
///     enables them from <see cref="CanGoBack" /> and <see cref="CanGoForward" />, and routes a click or Alt+Left and
///     Alt+Right to <see cref="GoBack" /> and <see cref="GoForward" /> only while the owner holds record navigation.
/// </remarks>
public interface IRecordHistoryOwner
{
    /// <summary>Whether the owner's record document is presented now, so the title-bar buttons operate its history.</summary>
    bool OwnsRecordNavigation { get; }

    /// <summary>Whether Back has somewhere to go (BMT: <see cref="RecordNavigationHistory{TLocation}.CanGoBack" />).</summary>
    bool CanGoBack { get; }

    /// <summary>Whether Forward has somewhere to go (BMT: <see cref="RecordNavigationHistory{TLocation}.CanGoForward" />).</summary>
    bool CanGoForward { get; }

    /// <summary>Moves the document back; does nothing when there is nowhere to go.</summary>
    void GoBack();

    /// <summary>Moves the document forward; does nothing when there is nowhere to go.</summary>
    void GoForward();

    /// <summary>Raised after the history or the ownership of record navigation changes.</summary>
    event EventHandler? HistoryChanged;
}
