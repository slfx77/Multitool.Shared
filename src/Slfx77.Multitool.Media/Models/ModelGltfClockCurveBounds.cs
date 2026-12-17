// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Adapts glTF curve-bound callers to the shared analytic clock sensitivity certificate.</summary>
internal sealed class ModelGltfClockCurveBounds
{
    private readonly SceneClockCurveBounds _core;

    /// <summary>Borrows lowered keys with the existing combined spherical/angular rotation policy.</summary>
    internal ModelGltfClockCurveBounds(IReadOnlyList<float> times, IReadOnlyList<float> values, int width,
        SceneInterpolation interpolation, bool rotation, CancellationToken token)
    {
        _core = new SceneClockCurveBounds(times, values, width, interpolation, rotation, token);
    }

    /// <summary>Returns the unchanged component, magnitude and angular bounds for source-time perturbation.</summary>
    internal (double AbsoluteComponentError, double ControlMagnitude, double AngularErrorDegrees) Error(
        double sourceMinimum, double sourceMaximum, double timeError, CancellationToken token)
    {
        return _core.Error(sourceMinimum, sourceMaximum, timeError, token);
    }
}
