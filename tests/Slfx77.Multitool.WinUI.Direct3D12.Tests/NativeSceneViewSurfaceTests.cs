using System.Numerics;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Covers the two claims in this project's remaining portable surface that are not the compiler's.</summary>
/// <remarks>
///     <para>
///         Four portable Direct3D12 files had no suite. Two of them — <c>NativeSceneInspectionSnapshot</c> and
///         <c>NativeSceneViewSnapshot</c> — are positional records whose every member the compiler writes, so a
///         test over them would assert C# rather than this code and they stay uncovered on purpose. The other
///         two carry claims that can actually be wrong.
///     </para>
///     <para>
///         <c>NativeSceneViewState</c> is an enum, and an enum's default is not a formality here: a view that
///         has never been prepared is whatever the zero value happens to name. Reordering the members would
///         silently make a fresh view report itself as prepared or presented rather than empty, so the default
///         is pinned rather than the member list.
///     </para>
///     <para>
///         <c>NativeSceneCameraClickEventArgs</c> is the opposite case: seven hand-written assignments, of
///         which three are <see cref="long" /> and two are <see cref="object" />. Nothing in the type system
///         separates them, so transposing any pair compiles and runs. Every value here is distinct so that a
///         transposition is a failure rather than a coincidence.
///     </para>
/// </remarks>
public sealed class NativeSceneViewSurfaceTests
{
    /// <summary>Builds a snapshot whose fields are distinct, so a misrouted one is visible.</summary>
    private static NativeSceneViewSnapshot Snapshot()
    {
        return new NativeSceneViewSnapshot(NativeSceneViewState.Prepared, 11L, null, 3, 5L, 7L, 9L, null, 2,
            0.25f, true, null, 0);
    }

    /// <summary>The default view-state value denotes an empty view.</summary>
    [Fact]
    public void AViewStateThatWasNeverSetIsEmptyRatherThanPresented()
    {
        // The zero value is what an unassigned field reports. If Empty stopped being first, a view that has
        // prepared nothing would claim to be showing something, which is the failure this pins.
        Assert.Equal(NativeSceneViewState.Empty, default);
        Assert.Equal(0, (int)NativeSceneViewState.Empty);
    }

    /// <summary>All declared lifecycle states, including faulted and disposed, have distinct values.</summary>
    [Fact]
    public void TheTerminalStatesAreDistinctFromEveryOtherState()
    {
        // Faulted and Disposed drive whether a caller may retry or must rebuild. Collapsing either onto
        // another member would compile and would make a disposed view look reusable.
        NativeSceneViewState[] all =
        [
            NativeSceneViewState.Empty, NativeSceneViewState.Preparing, NativeSceneViewState.Prepared,
            NativeSceneViewState.Presented, NativeSceneViewState.Faulted, NativeSceneViewState.Disposed
        ];

        Assert.Equal(all.Length, all.Distinct().Count());
    }

    /// <summary>Distinct click coordinates, snapshot, authorities and counters retain their correct property assignments.</summary>
    [Fact]
    public void EveryClickArgumentReachesItsOwnProperty()
    {
        // Seven positional arguments, three of them long and two object. A transposition is invisible to the
        // compiler, so each value is unique and each is checked against the property it was passed as.
        var position = new Vector2(12f, 34f);
        var snapshot = Snapshot();
        var viewAuthority = new object();
        var inputAuthority = new object();

        var args = new NativeSceneCameraClickEventArgs(position, snapshot, viewAuthority, inputAuthority,
            101L, 202L, 303L);

        Assert.Equal(position, args.Position);
        Assert.Same(snapshot, args.Snapshot);
        Assert.Same(viewAuthority, args.ViewAuthority);
        Assert.Same(inputAuthority, args.InputAuthority);
        Assert.Equal(101L, args.InputBinding);
        Assert.Equal(202L, args.CameraCommand);
        Assert.Equal(303L, args.Ordinal);
    }

    /// <summary>Click arguments preserve distinct view and input authority references.</summary>
    [Fact]
    public void TheTwoAuthoritiesAreNotInterchangeable()
    {
        // Both are plain object, so passing the same instance twice would hide a swap. Giving them different
        // instances is what makes the previous case able to fail.
        var viewAuthority = new object();
        var inputAuthority = new object();

        var args = new NativeSceneCameraClickEventArgs(Vector2.Zero, Snapshot(), viewAuthority, inputAuthority,
            1L, 2L, 3L);

        Assert.NotSame(args.ViewAuthority, args.InputAuthority);
        Assert.Same(viewAuthority, args.ViewAuthority);
    }

    /// <summary>Click arguments retain the exact snapshot and its request identity.</summary>
    [Fact]
    public void AClickCarriesTheSnapshotItWasRaisedWithRatherThanACopy()
    {
        // Inspection reads request identity off this snapshot to decide whether the click is still current.
        // A defensive copy here would break that identity check while every value still compared equal.
        var snapshot = Snapshot();

        var args = new NativeSceneCameraClickEventArgs(Vector2.One, snapshot, new object(), new object(),
            4L, 5L, 6L);

        Assert.Same(snapshot, args.Snapshot);
        Assert.Equal(11L, args.Snapshot.RequestIdentity);
    }

    /// <summary>A snapshot without explicit playback admission defaults to nonplayable and noncurrent with no loop interval.</summary>
    [Fact]
    public void ASnapshotThatWasNotAdmittedToPlayCannotPlay()
    {
        // CanPlay, PlaybackLoop and IsSourceCurrent are init-only and unset by the positional constructor.
        // Their defaults are the fail-safe answer: an unfilled snapshot must not report itself playable.
        var snapshot = Snapshot();

        Assert.False(snapshot.CanPlay);
        Assert.False(snapshot.IsSourceCurrent);
        Assert.Null(snapshot.PlaybackLoop);
        Assert.Null(snapshot.PlaybackIntervalEndSeconds);
    }
}
