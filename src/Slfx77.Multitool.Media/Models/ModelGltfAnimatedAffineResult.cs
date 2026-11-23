// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Owns helper keys certified against their input chords, retaining the original source and its evidence kind.</summary>
/// <remarks>
///     Rotation LINEAR means ideal shortest-path SLERP of mathematically normalized stored quaternions.
///     Scale and translation LINEAR mean real linear interpolation. Destination Float32 evaluation, clocks,
///     hierarchy composition, geometry displacement and mixed-policy GLB serialization require separate admission.
///     Raw Granny 2 candidates additionally require complete source-to-output comparison; factor bounds alone do not
///     qualify them.
///     Native-sample candidates retain finite chord deviations without imposing a fidelity limit against those
///     unqualified intermediate chords. Their endpoint storage checks and final native geometry checks remain separate.
/// </remarks>
internal sealed class ModelGltfAnimatedAffineResult
{
    /// <summary>Publishes fully prepared factor buffers and immutable source-indexed interval evidence.</summary>
    internal ModelGltfAnimatedAffineResult(ModelGltfAnimatedAffineInput input,
        float[] times, SceneTrs[] children, SceneTrs[] parents,
        ModelGltfAnimatedAffineSegment firstPoint, ModelGltfAnimatedAffineSegment[] segments)
    {
        Input = input;
        Times = Array.AsReadOnly(times);
        Children = Array.AsReadOnly(children);
        Parents = Array.AsReadOnly(parents);
        FirstPoint = firstPoint;
        Segments = Array.AsReadOnly(segments);
    }

    /// <summary>The exact existing local converter result, including raw controls and all earlier error terms.</summary>
    internal SceneGranny1SrtComponentConversionResult Source => Input.Source;

    /// <summary>The independent chord owner retaining any actual output clock and selector adaptation.</summary>
    internal ModelGltfAnimatedAffineInput Input { get; }

    /// <summary>Strictly increasing Float32 seconds in the input owner's declared domain.</summary>
    internal IReadOnlyList<float> Times { get; }

    /// <summary>Proper rotations on the retained original node, one per key.</summary>
    internal IReadOnlyList<SceneTrs> Children { get; }

    /// <summary>Signed scale, rotation and translation on one appended parent helper, one per key.</summary>
    internal IReadOnlyList<SceneTrs> Parents { get; }

    /// <summary>Closed first-point evidence, also covering a zero-duration source window.</summary>
    internal ModelGltfAnimatedAffineSegment FirstPoint { get; }

    /// <summary>One independently bounded chord deviation for every adjacent key pair; raw candidates remain unqualified.</summary>
    internal IReadOnlyList<ModelGltfAnimatedAffineSegment> Segments { get; }
}
