// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Processes;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Owns the editable direct-rig construction for one unchanged public writer plan.</summary>
/// <remarks>
///     <para>
///         The direct route measures the armature rests in Blender and builds one editable action per rig and clip
///         from the original source keys (<see cref="BlendDirectRigSet.TryPrepareAsync" />). No geometry or world
///         proof runs before the file is written: the writer samples the saved file instead
///         (<see cref="BlendSavedPoseAcceptance" />), and the geometry and world rows of this preparation are the
///         pre-sampling rows of <see cref="BlendSavedPoseRows" />.
///     </para>
///     <para>
///         The route was chosen when the document was planned (<see cref="BlendWritePlan.Route" />). A construction
///         that refuses the source fails the write with a message naming the planned route; the matrix-controller
///         route is never substituted.
///     </para>
/// </remarks>
internal sealed class BlendDirectRigPreparation
{
    private readonly BlendWritePlan _plan;

    private BlendDirectRigPreparation(BlendWritePlan plan, BlendDirectRigSet set)
    {
        _plan = plan;
        Set = set;
    }

    /// <summary>The measured rests and the editable actions built from the original source keys.</summary>
    internal BlendDirectRigSet Set { get; }

    /// <summary>Resolves the plan's pending rows for this construction, in their pre-sampling form.</summary>
    /// <param name="token">Cancels row traversal.</param>
    /// <returns>The plan's identities with no pending row.</returns>
    internal ModelFidelityReport ResolveFidelity(CancellationToken token) =>
        BlendDirectRigFidelity.Resolve(_plan, this, token);

    /// <summary>Measures the rests and builds the editable actions of a plan on the direct route.</summary>
    /// <param name="plan">A plan whose route is <see cref="BlendExportRoute.DirectActions" />.</param>
    /// <param name="token">The writer's deadline and caller cancellation.</param>
    /// <returns>The construction the writer packages.</returns>
    /// <exception cref="ArgumentException">The plan is not on the direct route.</exception>
    /// <exception cref="NotSupportedException">
    ///     The construction refused the source; the message names the planned route and states that no other route is
    ///     used. Resource failures and outstanding process retirement propagate unchanged.
    /// </exception>
    internal static async Task<BlendDirectRigPreparation> PrepareAsync(BlendWritePlan plan, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(plan);
        token.ThrowIfCancellationRequested();
        if (plan.Route != BlendExportRoute.DirectActions)
        {
            throw new ArgumentException("The plan was not planned on the direct editable-action route.",
                nameof(plan));
        }

        BlendDirectRigSet? set;
        try
        {
            set = await BlendDirectRigSet.TryPrepareAsync(plan.Document, plan.Options.Scale, plan.BlendEnvironment,
                token).ConfigureAwait(false);
        }
        catch (NotSupportedException error) when (IsOrdinaryRefusal(error))
        {
            token.ThrowIfCancellationRequested();
            throw Refused(error.Message, error);
        }

        token.ThrowIfCancellationRequested();
        return set is null
            ? throw Refused("its editable channels cannot be built from the measured armature rests within the " +
                            "direct-route limits.", null)
            : new BlendDirectRigPreparation(plan, set);
    }

    /// <summary>
    ///     Whether a refusal is an ordinary unsupported representation that the planned-route message may wrap,
    ///     rather than a resource failure or a refusal whose native process still awaits retirement.
    /// </summary>
    /// <param name="error">The refusal.</param>
    /// <returns>True for an ordinary refusal.</returns>
    internal static bool IsOrdinaryRefusal(NotSupportedException error) =>
        !SceneBoundResourceFailure.IsResourceFailure(error) &&
        error.Data[StreamingMediaProcess.RetirementDataKey] is not IAsyncDisposable;

    /// <summary>Builds the write-local recipe carrying the direct rigs and this preparation.</summary>
    /// <param name="token">Cancels the ownership check.</param>
    /// <returns>A recipe with the plan's presentation decisions and no matrix-route evidence.</returns>
    internal BlendRecipe Recipe(CancellationToken token)
    {
        Require(_plan, token);
        var original = _plan.Recipe;
        return new BlendRecipe(original.RootMatrix, original.RootScale, original.RootRotationAxis,
            original.RootRotationRadians, original.ImagePacking, original.Materials, original.BindProjections,
            original.GrannySrtPreparation, directRigs: Set, directPreparation: this);
    }

    /// <summary>Requires the exact plan this preparation was built for.</summary>
    /// <param name="plan">The plan a package or report claims.</param>
    /// <param name="token">Cancels the check.</param>
    /// <exception cref="ArgumentException">The preparation belongs to another plan, source or scale.</exception>
    internal void Require(BlendWritePlan plan, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!ReferenceEquals(plan, _plan))
        {
            throw new ArgumentException("Direct preparation belongs to another writer plan.", nameof(plan));
        }

        RequireSource(plan.Document, plan.Options.Scale, Set, token);
    }

    /// <summary>Requires the exact source, option scale and direct rigs of this preparation.</summary>
    /// <param name="document">The source a package or recipe claims.</param>
    /// <param name="scale">The option scale it claims.</param>
    /// <param name="set">The direct rigs it carries.</param>
    /// <param name="token">Cancels the check.</param>
    /// <exception cref="ArgumentException">Any of them differs from this preparation's.</exception>
    internal void RequireSource(ModelDocument document, double scale, BlendDirectRigSet? set, CancellationToken token)
    {
        Set.RequireSource(document, scale, token);
        if (!ReferenceEquals(set, Set))
        {
            throw new ArgumentException("Direct preparation requires its exact direct rigs.", nameof(set));
        }
    }

    /// <summary>States a construction refusal on the planned route.</summary>
    private static NotSupportedException Refused(string reason, Exception? inner)
    {
        return new NotSupportedException(
            "The planned direct editable-action route cannot be written for this source: " + reason + " The " +
            "matrix-controller route is not used instead, because the plan reports the direct route.", inner);
    }
}
