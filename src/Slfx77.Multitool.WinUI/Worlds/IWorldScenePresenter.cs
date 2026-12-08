// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Core.Worlds;

namespace Slfx77.Multitool.WinUI.Worlds;

/// <summary>Shows the 3D scene of a world catalog entry inside a <see cref="WorldViewerHost" />.</summary>
/// <remarks>
///     The shared default presenter composes a <see cref="WorldSceneDocument" /> through <c>ModelDocument</c> and the
///     shared native scene renderer; a consumer renderer (such as Bethesda Multitool's World tab renderer) implements
///     this interface around its own viewport. A presenter is reused across entries through
///     <see cref="SetPresentationAsync" /> and owns its native resources: the host disposes it when it is replaced or the
///     host is disposed. Every member runs on the UI thread.
///     <para>
///         Selection is by element identity, the identity an entry's map markers share, so one selection follows a
///         switch between the 2D and 3D views. <see cref="Elements" /> bridges those identities to the presenter's own
///         <see cref="InspectionTarget" /> domain under the identity rules of <see cref="IWorldElementTargets" />: full
///         64-bit identities both ways, a domain scoped to the presented document and source generation, foreign, stale
///         and unknown elements rejected.
///     </para>
/// </remarks>
public interface IWorldScenePresenter : IAsyncDisposable
{
    /// <summary>Gets the viewport the host places in its view area.</summary>
    FrameworkElement View { get; }

    /// <summary>Moves keyboard focus into the 3D viewport after leaving a scene cover.</summary>
    void FocusViewport() => View.Focus(FocusState.Programmatic);

    /// <summary>Gets the presenter's generic camera settings for the host's settings slot, or null for none.</summary>
    FrameworkElement? SettingsPanel { get; }

    /// <summary>Gets the presentation shown or being prepared, or null.</summary>
    WorldScenePresentation? Presentation { get; }

    /// <summary>Gets whether the presentation has presented a frame and accepts camera commands.</summary>
    /// <remarks>
    ///     A prepared scene accepts selection and reports its camera before its first frame; camera commands wait for
    ///     readiness, and <see cref="StateChanged" /> reports it.
    /// </remarks>
    bool IsReady { get; }

    /// <summary>Gets whether a presentation is being prepared or has not presented its first frame yet.</summary>
    bool IsPreparing { get; }

    /// <summary>Gets why the last presentation was refused or failed, or null.</summary>
    Exception? Failure { get; }

    /// <summary>Gets the bridge from element identities to the presenter's selection domain, or null without a scene.</summary>
    IWorldElementTargets? Elements { get; }

    /// <summary>Gets the selected element's full identity, or null.</summary>
    ulong? SelectedElementId { get; }

    /// <summary>Gets the selected element's occurrence in <see cref="Elements" />' domain, or null.</summary>
    InspectionTarget? SelectedTarget { get; }

    /// <summary>Gets the notes on the shown scene, in the order they were found; empty for a presenter that publishes none.</summary>
    /// <remarks>
    ///     A new list whenever the notes change, reported by <see cref="StateChanged" />. Notes are never drawn over the
    ///     scene (owner request, October 2026): <see cref="WorldViewerHost" /> shows the first
    ///     <see cref="WorldSceneNoteKind.Warning" /> in its status line and no information note; a consumer may log
    ///     them. The default member publishes none, so an implementer that has no notes need not change.
    /// </remarks>
    IReadOnlyList<WorldSceneNote> Notes => [];

    /// <summary>Prepares and shows a scene, replacing the current one.</summary>
    /// <param name="presentation">The entry's scene.</param>
    /// <param name="cancellationToken">The presentation's lifetime: cancellation abandons it.</param>
    /// <returns>
    ///     True when the scene is prepared and bound (<see cref="IsReady" /> follows with its first frame); false when it
    ///     was refused, failed (see <see cref="Failure" />) or canceled.
    /// </returns>
    /// <exception cref="ArgumentNullException">The presentation is null.</exception>
    /// <exception cref="ObjectDisposedException">The presenter was disposed.</exception>
    Task<bool> SetPresentationAsync(WorldScenePresentation presentation, CancellationToken cancellationToken);

    /// <summary>Clears the scene and waits for its native resources to retire.</summary>
    /// <returns>The clear operation.</returns>
    Task ClearAsync();

    /// <summary>Starts or stops presenting while the view is shown or hidden, keeping the scene and camera.</summary>
    /// <param name="active">Whether the view is shown.</param>
    void SetPresentationActive(bool active);

    /// <summary>Gets the current camera, or null before a scene is prepared and bound.</summary>
    /// <returns>The immutable camera.</returns>
    CameraNavigationState? CaptureCamera();

    /// <summary>Moves the camera, keeping the current movement mode; walking re-seats the eye on the ground.</summary>
    /// <param name="camera">A camera in the presented document's frame.</param>
    /// <returns>False when not ready or the camera is not admitted; the previous camera is kept.</returns>
    /// <exception cref="ArgumentNullException">The camera is null.</exception>
    bool TryApplyCamera(CameraNavigationState camera);

    /// <summary>Selects an element, or clears the selection, without raising <see cref="SelectionChanged" />.</summary>
    /// <param name="elementId">The element's full identity, or null to clear.</param>
    /// <returns>False before a scene is prepared, or when the element is not a selectable element of the scene.</returns>
    bool SelectElement(ulong? elementId);

    /// <summary>Selects an element and moves the camera to frame it.</summary>
    /// <param name="elementId">The element's full identity.</param>
    /// <returns>False when not ready, the element is unknown or the camera cannot frame it.</returns>
    bool NavigateToElement(ulong elementId);

    /// <summary>Raised after a user pick or a clear in the presenter changed the selection; not for host calls.</summary>
    event EventHandler? SelectionChanged;

    /// <summary>
    ///     Raised after <see cref="IsReady" />, <see cref="IsPreparing" />, <see cref="Failure" /> or <see cref="Notes" />
    ///     changed.
    /// </summary>
    event EventHandler? StateChanged;
}
