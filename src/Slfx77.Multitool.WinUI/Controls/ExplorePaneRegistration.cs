using Microsoft.UI.Xaml;

namespace Slfx77.Multitool.WinUI.Controls;

/// <summary>Describes one persistent application pane borrowed by an existing Explore shell.</summary>
/// <param name="Id">The nonblank invariant pane identity, unique within the shell.</param>
/// <param name="Factory">Returns the pane once at registration. The application mounts and owns it.</param>
/// <param name="SetPresentationActive">
///     Optional synchronous activity command. The application tracks and drains any
///     asynchronous work it starts.
/// </param>
/// <param name="SelectVariant">
///     Optional synchronous presentation change within the same pane, such as archive metadata or
///     assets.
/// </param>
/// <remarks>Callbacks execute on the shell's UI thread. Registration transfers no source, control or disposal ownership.</remarks>
public sealed record ExplorePaneRegistration(
    string Id,
    Func<FrameworkElement> Factory,
    Action<bool>? SetPresentationActive = null,
    Action<string?>? SelectVariant = null);
