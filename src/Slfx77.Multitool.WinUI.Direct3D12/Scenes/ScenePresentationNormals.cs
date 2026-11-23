using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Retains bounded presented or application-requested normals for two alternating pose identities.</summary>
/// <remarks>
///     The renderer serializes calls and owns these buffers; borrowed source normal publications remain unchanged.
///     The budget reserves both pose identities up front, including each workspace's transactional banks.
/// </remarks>
internal sealed class ScenePresentationNormals
{
    private readonly SceneNormalEvaluator _evaluator;
    private readonly SceneNormalWorkspace _firstNormals;
    private readonly ScenePoseWorkspace _firstPose;
    private readonly long _workspaceBudget;
    private SceneNormalWorkspace? _secondNormals;
    private ScenePoseWorkspace? _secondPose;

    /// <summary>Allocates one camera-dependent workspace and reserves equal capacity for an alternate sample pair.</summary>
    /// <param name="pose">The initial exact pose identity.</param>
    /// <param name="minimumReciprocalCondition">The caller's existing normal policy, retained unchanged.</param>
    /// <param name="maximumBytes">
    ///     Total numeric payload budget for both owned workspaces, excluding borrowed inputs and
    ///     headers.
    /// </param>
    /// <param name="sourcePrimitives">
    ///     Optional exact primitive ordinals whose normals an application shader consumes
    ///     even when their retained materials are unlit. The evaluator snapshots and validates this list.
    /// </param>
    internal ScenePresentationNormals(ScenePoseWorkspace pose, double minimumReciprocalCondition,
        long maximumBytes = SceneNormalEvaluator.DefaultMaxBufferBytes,
        IReadOnlyList<(int MeshIndex, int PrimitiveIndex)>? sourcePrimitives = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maximumBytes);
        _evaluator = sourcePrimitives is { Count: > 0 }
            ? SceneNormalEvaluator.CreateForSourcePrimitives(pose.Document, sourcePrimitives,
                minimumReciprocalCondition)
            : new SceneNormalEvaluator(pose.Document, minimumReciprocalCondition);
        _workspaceBudget = maximumBytes / 2;
        _firstPose = pose;
        _firstNormals = _evaluator.CreateWorkspace(pose, _workspaceBudget);
    }

    /// <summary>Computes directions for the current presented joint palette without advancing the animation sample.</summary>
    /// <param name="pose">One of the two fixed pose identities from the scene's complete sample owner.</param>
    /// <param name="presentation">The successfully published camera presentation, or null for ordinary posed normals.</param>
    /// <param name="cancellationToken">Cancellation preserves the preceding normal publication.</param>
    /// <returns>Borrowed complete directions, valid until this pose identity is evaluated again.</returns>
    /// <exception cref="InvalidOperationException">More than two pose identities are supplied.</exception>
    internal SceneNormalWorkspace Evaluate(ScenePoseWorkspace pose, ScenePresentationWorkspace? presentation,
        CancellationToken cancellationToken)
    {
        SceneNormalWorkspace normals;
        if (ReferenceEquals(pose, _firstPose))
        {
            normals = _firstNormals;
        }
        else if (ReferenceEquals(pose, _secondPose))
        {
            normals = _secondNormals!;
        }
        else
        {
            if (_secondPose is not null)
            {
                throw new InvalidOperationException(
                    "Presented normals require the renderer's two fixed pose identities.");
            }

            normals = _evaluator.CreateWorkspace(pose, _workspaceBudget, cancellationToken);
            _secondPose = pose;
            _secondNormals = normals;
        }

        if (presentation is null)
        {
            _evaluator.Evaluate(pose, normals, cancellationToken);
        }
        else
        {
            _evaluator.EvaluatePresentation(pose, normals, presentation, cancellationToken);
        }

        return normals;
    }
}
