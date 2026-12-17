// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Reserves exact native report identities that the write completes from its own preparation.</summary>
/// <remarks>
///     The matrix-controller route resolves these rows from its measured bindings and the saved file's sample
///     (<see cref="BlendNativeSampledPreparation" />); the direct route from its own construction
///     (<see cref="BlendDirectRigFidelity" />).
/// </remarks>
internal static class BlendNativeFidelity
{
    internal const string PendingReason = "native-geometry-preparation-required";
    private const string PositionFeature = "geometry/native-position";
    private const string NormalFeature = "geometry/native-normal";
    private const string AmplitudeFeature = "geometry/native-normal-amplitude";
    private const string ZeroFeature = "geometry/native-zero-normals";

    /// <summary>Declares outstanding native work without claiming an approximation or changing the feature identity.</summary>
    internal static ModelFidelityRow Pending(SceneElementRef target, string feature, string description)
    {
        return new ModelFidelityRow(target, feature, null, PendingReason, description);
    }

    /// <summary>Reserves every original measured binding while retaining an explicit absence of static projections.</summary>
    internal static ReadOnlyCollection<BlendBindProjection?> AddSkins(ModelDocument document,
        List<ModelFidelityRow> rows, CancellationToken token)
    {
        if (document.Skins.Count > 65_536)
        {
            throw SceneBoundResourceFailure.Create(
                "Native Blender skin planning exceeds its bounded original palette domain.");
        }

        for (var skin = 0; skin < document.Skins.Count; skin++)
        {
            token.ThrowIfCancellationRequested();
            rows.Add(Pending(new SceneElementRef(SceneElementKind.Skin, skin), "bind",
                "Native bone rests and helper factors must be measured and included in complete geometry preparation before this bind can be assessed."));
        }

        return Array.AsReadOnly(new BlendBindProjection?[document.Skins.Count]);
    }

    /// <summary>Reserves independent true-rest and every original-clip geometry identity before native execution.</summary>
    internal static void AddPhases(ModelDocument document, List<ModelFidelityRow> rows, CancellationToken token)
    {
        for (var phase = 0; phase <= document.Animations.Count; phase++)
        {
            token.ThrowIfCancellationRequested();
            var target = phase == 0
                ? new SceneElementRef(SceneElementKind.Document)
                : new SceneElementRef(SceneElementKind.Animation, phase - 1);
            rows.Add(Pending(target, PositionFeature,
                "Complete original-placement position comparison requires native write-time preparation."));
            rows.Add(Pending(target, NormalFeature,
                "Complete original-placement normal-direction comparison requires native write-time preparation."));
            rows.Add(Pending(target, AmplitudeFeature,
                "Raw stored normal amplitude remains unmeasured until complete phase preparation."));
            rows.Add(Pending(target, ZeroFeature,
                "Undefined stored-zero normal pairs remain uncounted until complete phase preparation."));
            if (rows.Count > ModelFidelityReport.MaximumRows)
            {
                throw new InvalidDataException("The complete native phase report exceeds the shared row allowance.");
            }
        }
    }
}
