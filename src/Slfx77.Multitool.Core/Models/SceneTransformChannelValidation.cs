// SPDX-License-Identifier: 0BSD

using static Slfx77.Multitool.Core.Models.SceneValidation;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Validates source channel states without converting constants or source curves into artificial keys.</summary>
internal static class SceneTransformChannelValidation
{
    /// <summary>Checks the exact payload required by a driven state and preserves an independent keyed fallback.</summary>
    /// <param name="track">The immutable component declaration with an already validated target and property.</param>
    /// <param name="allowSignedTimes">Whether a clip/controller clock admits signed ordinary key times.</param>
    /// <param name="cancellationToken">Cancels key and source-payload traversal.</param>
    /// <exception cref="InvalidDataException">The state and its payload disagree, or numeric/key data are invalid.</exception>
    internal static void Validate(SceneTransformTrack track, bool allowSignedTimes, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Enum.IsDefined(track.State))
        {
            Fail("Unknown animation channel state.");
        }

        if (!Enum.IsDefined(track.Interpolation))
        {
            Fail("Unsupported transform interpolation.");
        }

        if (track.Interpolation is SceneInterpolation.GamebryoCounterWarpedNlerp or SceneInterpolation.GamebryoSquad &&
            (track.Property != SceneTransformProperty.Rotation || track.State != SceneAnimationChannelState.Keyed))
        {
            Fail("Gamebryo rotation interpolation requires a keyed quaternion rotation channel.");
        }

        if (track.Interpolation == SceneInterpolation.GamebryoSquad)
        {
            if (track.GamebryoSquadPolicy is not { } policy || !Enum.IsDefined(policy))
            {
                Fail("Gamebryo Squad requires an explicit known nested normalization policy.");
            }
        }
        else if (track.GamebryoSquadPolicy is not null)
        {
            Fail("A Gamebryo Squad normalization policy cannot be attached to another interpolation.");
        }

        if (track.Interpolation == SceneInterpolation.Granny &&
            (track.State != SceneAnimationChannelState.Keyed || track.Property == SceneTransformProperty.Rotation))
        {
            Fail(
                "Granny numeric interpolation requires keyed translation or scale; rotation needs a qualified amplitude policy.");
        }

        var width = track.Property == SceneTransformProperty.Rotation ? 4 : 3;
        if (track.StaticValue is { } value)
        {
            ValidateStatic(value, width);
        }

        if (track.State != SceneAnimationChannelState.Keyed)
        {
            if (track.Times.Count != 0 || track.Values.Count != 0 || track.Spline is not null ||
                track.GrannyCurve is not null ||
                track.TbcParameters is not null || track.TbcEndpoints is not null)
            {
                Fail("Constant and undriven transform channels cannot carry key or curve payloads.");
            }

            if (track.State == SceneAnimationChannelState.NotDriven && track.StaticValue is not null)
            {
                Fail("An undriven transform channel cannot carry a static value.");
            }

            if (track.State == SceneAnimationChannelState.Constant && track.StaticValue is null)
            {
                Fail("A constant transform channel requires its complete static value.");
            }

            return;
        }

        SceneTbcTrackValidation.Validate(track.Interpolation, track.Times.Count, width,
            track.TbcParameters, track.TbcEndpoints, cancellationToken);
        if (track.Interpolation == SceneInterpolation.Tbc && track.Property == SceneTransformProperty.Rotation)
        {
            Fail(
                "TBC quaternion rotation requires a quaternion-specific curve; component TBC is not a Squad approximation.");
        }

        if (track.Interpolation == SceneInterpolation.Granny)
        {
            if (track.GrannyCurve is null || track.GrannyCurve.ComponentCount != width ||
                track.Times.Count != 0 || track.Values.Count != 0 || track.Spline is not null)
            {
                Fail(
                    "A keyed Granny transform requires an exact-width source curve and no other key or spline payload.");
            }

            return;
        }

        if (track.GrannyCurve is not null)
        {
            Fail("Only keyed Granny interpolation can carry nonuniform Granny controls.");
        }

        if (track.Interpolation == SceneInterpolation.BSpline)
        {
            if (track.Spline is null || track.Spline.ComponentCount != width || track.Times.Count != 0 ||
                track.Values.Count != 0)
            {
                Fail("A keyed B-spline transform requires an exact-width source curve and no expanded key arrays.");
            }

            return;
        }

        if (track.Spline is not null)
        {
            Fail("Only keyed B-spline interpolation can carry B-spline controls.");
        }

        // Its ordinary key-major layout is shared with linear keys, but its quaternion sampling policy is not.
        var componentLayout = track.Interpolation switch
        {
            SceneInterpolation.GamebryoCounterWarpedNlerp => SceneInterpolation.Linear,
            SceneInterpolation.GamebryoSquad => SceneInterpolation.Hermite,
            _ => track.Interpolation
        };
        SceneAnimationValidation.ValidateValues(track.Times, track.Values, width, componentLayout,
            allowSignedTimes, cancellationToken);
        if (track.Property == SceneTransformProperty.Rotation)
        {
            SceneAnimationValidation.ValidateRotations(track, cancellationToken);
        }
    }

    /// <summary>Checks finite exact-width source components without normalizing a retained quaternion or changing signed zero.</summary>
    /// <param name="values">The original constant or keyed fallback.</param>
    /// <param name="width">Three for translation/scale, or four for a nonzero rotation.</param>
    private static void ValidateStatic(IReadOnlyList<float> values, int width)
    {
        if (values.Count != width)
        {
            Fail("A static transform value requires its complete component vector.");
        }

        double squared = 0;
        foreach (var value in values)
        {
            if (!float.IsFinite(value))
            {
                Fail("Static transform values must be finite.");
            }

            squared += (double)value * value;
        }

        if (width == 4 && squared == 0)
        {
            Fail("A static rotation cannot be a zero quaternion.");
        }
    }
}
