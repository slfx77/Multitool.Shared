// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     A scripted walker collision provider for the walker threading tests: one ground height for every column, a
///     scaled horizontal answer and a jump admission the test sets, and every walker query recorded with what it
///     received.
/// </summary>
/// <remarks>
///     Each walker answer carries a new <see cref="CameraWalkerTestState" /> whose serial is the received one plus one,
///     so a test can tell which state reached which query. <see cref="Counter" /> is the provider's own count of walker
///     queries, the mutable counter a provider keeping its walker inside itself would use: unlike the serial, it never
///     returns to an earlier value. The base members answer the same surfaces without any state and are counted apart.
/// </remarks>
internal sealed class CameraWalkerTestCollision : ICameraWalkerCollisionProvider
{
    /// <summary>The ground height both ground members answer; null is unknown ground.</summary>
    internal float? Ground { get; set; }

    /// <summary>The fraction of a requested move both horizontal members admit.</summary>
    internal float HorizontalFraction { get; set; } = 1;

    /// <summary>Whether the walker ground answer admits a held jump.</summary>
    internal bool JumpAdmitted { get; set; } = true;

    /// <summary>The provider named on every state this one creates or answers with; null names this provider.</summary>
    internal CameraWalkerTestCollision? Owner { get; set; }

    /// <summary>Whether the walker members answer with a default value, which carries no state.</summary>
    internal bool EmptyAnswers { get; set; }

    /// <summary>A failure the walker ground member throws after recording its query; null answers normally.</summary>
    internal Exception? GroundFailure { get; set; }

    /// <summary>The number of states created.</summary>
    internal int Created { get; private set; }

    /// <summary>The provider's own count of walker queries so far.</summary>
    internal int Counter { get; private set; }

    /// <summary>The number of base member queries.</summary>
    internal int BaseQueries { get; private set; }

    /// <summary>Every walker query in order.</summary>
    internal List<Query> Queries { get; } = [];

    /// <summary>Gets that the provider samples ground.</summary>
    public bool CanSampleGround => true;

    /// <summary>Gets that the provider has no ceilings.</summary>
    public bool CanSampleCeiling => false;

    /// <summary>Gets that the provider constrains horizontal moves.</summary>
    public bool CanResolveHorizontal => true;

    /// <summary>Creates a state with serial 0, named for <see cref="Owner" /> when it is set.</summary>
    /// <returns>The new state.</returns>
    public CameraWalkerState CreateWalkerState()
    {
        Created++;
        return new CameraWalkerTestState(Owner ?? this, 0);
    }

    /// <summary>Records the query and admits the configured fraction of the move.</summary>
    /// <param name="eye">The eye, unused by this flat fixture.</param>
    /// <param name="requestedDisplacement">The requested move.</param>
    /// <param name="worldUp">The height axis.</param>
    /// <param name="walkerStep">The walker's step.</param>
    /// <param name="cancellationToken">Cancellation for the query.</param>
    /// <returns>The scaled move and the next state, or a default answer.</returns>
    public CameraWalkerMove ResolveWalkerHorizontal(Vector3 eye, Vector3 requestedDisplacement, Vector3 worldUp,
        CameraWalkerStep walkerStep, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var serial = Record("move", walkerStep, requestedDisplacement);
        return EmptyAnswers
            ? default
            : new CameraWalkerMove(requestedDisplacement * HorizontalFraction, Next(serial));
    }

    /// <summary>Records the query, then fails or answers the configured ground and admission.</summary>
    /// <param name="eye">The eye, unused by this flat fixture.</param>
    /// <param name="worldUp">The height axis.</param>
    /// <param name="walkerStep">The walker's step.</param>
    /// <param name="cancellationToken">Cancellation for the query.</param>
    /// <returns>The ground, the admission and the next state, or a default answer.</returns>
    public CameraWalkerGround SampleWalkerGround(Vector3 eye, Vector3 worldUp, CameraWalkerStep walkerStep,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var serial = Record("ground", walkerStep, Vector3.Zero);
        if (GroundFailure is { } failure)
        {
            throw failure;
        }

        return EmptyAnswers ? default : new CameraWalkerGround(Ground, JumpAdmitted, Next(serial));
    }

    /// <summary>Answers the ground height without any walker state.</summary>
    /// <param name="eye">The eye, unused by this flat fixture.</param>
    /// <param name="worldUp">The height axis.</param>
    /// <param name="cancellationToken">Cancellation for the query.</param>
    /// <returns>The ground height.</returns>
    public float? SampleGround(Vector3 eye, Vector3 worldUp, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        BaseQueries++;
        return Ground;
    }

    /// <summary>Answers no ceiling; never asked, since the provider reports none.</summary>
    /// <param name="eye">The eye.</param>
    /// <param name="worldUp">The height axis.</param>
    /// <param name="cancellationToken">Cancellation for the query.</param>
    /// <returns>Null.</returns>
    public float? SampleCeiling(Vector3 eye, Vector3 worldUp, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        BaseQueries++;
        return null;
    }

    /// <summary>Admits the configured fraction of the move without any walker state.</summary>
    /// <param name="eye">The eye, unused by this flat fixture.</param>
    /// <param name="requestedDisplacement">The requested move.</param>
    /// <param name="worldUp">The height axis.</param>
    /// <param name="cancellationToken">Cancellation for the query.</param>
    /// <returns>The scaled move.</returns>
    public Vector3 ResolveHorizontal(Vector3 eye, Vector3 requestedDisplacement, Vector3 worldUp,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        BaseQueries++;
        return requestedDisplacement * HorizontalFraction;
    }

    /// <summary>Records one walker query and advances the provider's own counter.</summary>
    /// <param name="member">"move" or "ground".</param>
    /// <param name="walkerStep">The step received.</param>
    /// <param name="requested">The requested move, zero for a ground query.</param>
    /// <returns>The serial of the state received, or -1 for a state of another type.</returns>
    private int Record(string member, CameraWalkerStep walkerStep, Vector3 requested)
    {
        var serial = walkerStep.State is CameraWalkerTestState state ? state.Serial : -1;
        Queries.Add(new Query(member, serial, Counter, !ReferenceEquals(walkerStep.State.Provider, this),
            walkerStep.Facing, walkerStep.ElapsedSeconds, requested));
        Counter++;
        return serial;
    }

    /// <summary>Creates the state an answer carries: the received serial plus one.</summary>
    /// <param name="serial">The serial received.</param>
    /// <returns>The next state, named for <see cref="Owner" /> when it is set.</returns>
    private CameraWalkerTestState Next(int serial)
    {
        return new CameraWalkerTestState(Owner ?? this, serial + 1);
    }

    /// <summary>One recorded walker query.</summary>
    /// <param name="Member">"move" or "ground".</param>
    /// <param name="Serial">The serial of the state received, or -1 for a state of another type.</param>
    /// <param name="Counter">The provider's own count of walker queries before this one.</param>
    /// <param name="Foreign">Whether the state received was created by another provider.</param>
    /// <param name="Facing">The facing received.</param>
    /// <param name="ElapsedSeconds">The elapsed seconds received.</param>
    /// <param name="Requested">The requested move, zero for a ground query.</param>
    internal readonly record struct Query(
        string Member,
        int Serial,
        int Counter,
        bool Foreign,
        Vector3 Facing,
        float ElapsedSeconds,
        Vector3 Requested);
}
