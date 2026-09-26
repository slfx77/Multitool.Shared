// SPDX-License-Identifier: 0BSD
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks new numeric track domains through complete document structural validation.</summary>
public sealed class SceneCurveTrackValidationTests
{
    /// <summary>A clip may consist entirely of Euler, property and independently timed target curves.</summary>
    [Fact]
    public void TypedTracksAreValidWithoutLegacyChannels()
    {
        var clip = new SceneAnimation("typed", [],
            eulerRotationTracks: [Euler(0)],
            propertyTracks:
            [
                new(new(ScenePropertyKind.MaterialBaseColor, 0), Vector()),
                new(new(ScenePropertyKind.MaterialSpecularColor, 0), Vector()),
                new(new(ScenePropertyKind.MaterialAmbientColor, 0), Vector()),
                new(new(ScenePropertyKind.MaterialEmissiveColor, 0), Vector()),
                new(new(ScenePropertyKind.MaterialAlpha, 0), Scalar()),
                new(new(ScenePropertyKind.MaterialEmissiveStrength, 0), Scalar()),
                new(new(ScenePropertyKind.LayerOffsetU, 0, 0), Scalar()),
                new(new(ScenePropertyKind.LayerOffsetV, 0, 0), Scalar()),
                new(new(ScenePropertyKind.LayerScaleU, 0, 0), Scalar()),
                new(new(ScenePropertyKind.LayerScaleV, 0, 0), Scalar()),
                new(new(ScenePropertyKind.LayerRotation, 0, 0), Scalar()),
                new(new(ScenePropertyKind.NodeVisibility, 2), new(1, [0, 1], [0, 1], SceneInterpolation.Step))
            ],
            morphTargetTracks:
            [
                new(0, 0, Scalar()),
                new(0, 1, new(1, [0.25f, 2], [0.5f, 1], SceneInterpolation.Step)),
                new(1, 0, new(1, [], [], state: SceneAnimationChannelState.Constant, staticValue: [0.75f]))
            ]);

        Validate(clip);
    }

    /// <summary>Euler targets require an exact node, supported order and explicit authored TRS.</summary>
    [Fact]
    public void EulerRejectsInvalidNodeOrderAndMissingTrs()
    {
        Reject(new("negative", [], eulerRotationTracks: [Euler(-1)]));
        Reject(new("absent", [], eulerRotationTracks: [Euler(3)]));
        Reject(new("matrix-only", [], eulerRotationTracks: [Euler(2)]));
        Reject(new("order", [], eulerRotationTracks: [new(0, (SceneEulerOrder)99, Scalar(), Scalar(), Scalar())]));
    }

    /// <summary>Independent Euler axes do not permit duplicate or competing quaternion and matrix rotation drivers.</summary>
    [Fact]
    public void EulerConflictsWithDuplicateQuaternionAndMatrixDrivers()
    {
        Reject(new("duplicate", [], eulerRotationTracks: [Euler(0), Euler(0)]));
        Reject(new("quaternion", [], transformTracks: [new(0, SceneTransformProperty.Rotation, [0], [0, 0, 0, 1])],
            eulerRotationTracks: [Euler(0)]));
        Reject(new("matrix", [], matrixTracks: [new(0, [0], [Matrix4x4.Identity], SceneMatrixInterpolation.PreviousKey)],
            eulerRotationTracks: [Euler(0)]));
        Validate(new("separate component", [], transformTracks: [new(0, SceneTransformProperty.Translation, [0], [0, 0, 0])],
            eulerRotationTracks: [Euler(0)]));
    }

    /// <summary>Each track kind enforces its numeric width rather than coercing or dropping components.</summary>
    [Fact]
    public void TargetKindsRequireTheirExactCurveWidth()
    {
        var pair = new SceneCurve(2, [0], [0, 1]);
        Reject(new("Euler width", [], eulerRotationTracks: [new(0, SceneEulerOrder.Xyz, pair, Scalar(), Scalar())]));
        Reject(new("color width", [], propertyTracks: [new(new(ScenePropertyKind.MaterialBaseColor, 0), Scalar())]));
        Reject(new("scalar width", [], propertyTracks: [new(new(ScenePropertyKind.MaterialAlpha, 0), Vector())]));
        Reject(new("morph width", [], morphTargetTracks: [new(0, 0, pair)]));
    }

    /// <summary>Property indices are checked in their own domains, with layer ordinals permitted only on layer properties.</summary>
    [Fact]
    public void PropertiesRejectInvalidDomainsAndExtraneousLayerOrdinals()
    {
        ScenePropertyTarget[] targets =
        [
            new((ScenePropertyKind)99, 0),
            new(ScenePropertyKind.MaterialAlpha, -1),
            new(ScenePropertyKind.MaterialAlpha, 2),
            new(ScenePropertyKind.MaterialAlpha, 0, 0),
            new(ScenePropertyKind.NodeVisibility, 3),
            new(ScenePropertyKind.NodeVisibility, 2, 0),
            new(ScenePropertyKind.LayerOffsetU, 0),
            new(ScenePropertyKind.LayerOffsetU, 0, 2),
            new(ScenePropertyKind.LayerOffsetU, 1, 0)
        ];
        foreach (var target in targets)
        {
            var curve = target.Kind == ScenePropertyKind.NodeVisibility
                ? new SceneCurve(1, [0], [1], SceneInterpolation.Step) : Scalar();
            Reject(new("target", [], propertyTracks: [new(target, curve)]));
        }
    }

    /// <summary>Two identical texture bindings remain distinct ordered occurrences, while the same target cannot be repeated.</summary>
    [Fact]
    public void LayerOccurrenceIdentityIsNotItsBinding()
    {
        var first = new ScenePropertyTrack(new(ScenePropertyKind.LayerOffsetU, 0, 0), Scalar());
        var second = new ScenePropertyTrack(new(ScenePropertyKind.LayerOffsetU, 0, 1), Scalar());
        var otherProperty = new ScenePropertyTrack(new(ScenePropertyKind.LayerOffsetV, 0, 0), Scalar());
        var valid = Fixture(new("occurrences", [], propertyTracks: [first, second, otherProperty]));
        Assert.Equal(valid.Materials[0].Layers[0].Binding, valid.Materials[0].Layers[1].Binding);
        SceneValidation.ValidateStructure(valid, TestContext.Current.CancellationToken);

        Reject(new("duplicate occurrence", [], propertyTracks: [first, new(first.Target, Scalar())]));
        Reject(new("duplicate material", [], propertyTracks:
            [new(new(ScenePropertyKind.MaterialAlpha, 0), Scalar()), new(new(ScenePropertyKind.MaterialAlpha, 0), Scalar())]));
    }

    /// <summary>Visibility accepts only binary STEP values, including retained keyed fallbacks and constants.</summary>
    [Fact]
    public void VisibilityValidatesInterpolationKeysFallbackAndConstant()
    {
        var target = new ScenePropertyTarget(ScenePropertyKind.NodeVisibility, 0);
        Validate(new("binary keys", [], propertyTracks: [new(target, new(1, [0, 1], [0, 1], SceneInterpolation.Step, staticValue: [0]))]));
        Validate(new("binary constant", [], propertyTracks: [new(target, new(1, [], [], SceneInterpolation.Step,
            SceneAnimationChannelState.Constant, [1]))]));
        Reject(new("linear visibility", [], propertyTracks: [new(target, Scalar())]));
        Reject(new("nonbinary key", [], propertyTracks: [new(target, new(1, [0, 1], [0, 0.5f], SceneInterpolation.Step))]));
        Reject(new("nonbinary fallback", [], propertyTracks: [new(target, new(1, [0, 1], [0, 1], SceneInterpolation.Step, staticValue: [2]))]));
        Reject(new("nonbinary constant", [], propertyTracks: [new(target, new(1, [], [], SceneInterpolation.Step,
            SceneAnimationChannelState.Constant, [-1]))]));
    }

    /// <summary>Per-target morph identity includes the node placement and cannot overlap a complete vector driver.</summary>
    [Fact]
    public void MorphTargetsRejectMissingAndCompetingDomains()
    {
        Reject(new("negative target", [], morphTargetTracks: [new(0, -1, Scalar())]));
        Reject(new("absent target", [], morphTargetTracks: [new(0, 2, Scalar())]));
        Reject(new("absent node", [], morphTargetTracks: [new(3, 0, Scalar())]));
        Reject(new("no mesh", [], morphTargetTracks: [new(2, 0, Scalar())]));
        Reject(new("duplicate target", [], morphTargetTracks: [new(0, 0, Scalar()), new(0, 0, Scalar())]));
        Reject(new("vector overlap", [new(0, 2, [0], [0, 0])], morphTargetTracks: [new(0, 1, Scalar())]));
        Validate(new("separate placement", [new(0, 2, [0], [0, 0])], morphTargetTracks: [new(1, 1, Scalar())]));
    }

    /// <summary>All numeric track families require an explicit inherited or local clock for signed source times.</summary>
    /// <param name="kind">The numeric target family under validation.</param>
    [Theory]
    [InlineData("Euler")]
    [InlineData("property")]
    [InlineData("morph")]
    public void SignedCurvesUseClipOrTrackClock(string kind)
    {
        var curve = new SceneCurve(1, [-1, 1], [0, 1]);
        var clock = new SceneAnimationClock(1, -1, -1, 1, SceneAnimationCycle.Clamp);
        Reject(SignedClip(kind, curve, null, null));
        Validate(SignedClip(kind, curve, clock, null));
        Validate(SignedClip(kind, curve, null, clock));
    }

    /// <summary>Builds one signed family without adding clocks to the curve itself.</summary>
    /// <param name="kind">Euler, property or morph.</param>
    /// <param name="curve">The signed scalar payload.</param>
    /// <param name="clipClock">Optional inherited clock.</param>
    /// <param name="trackClock">Optional local controller clock.</param>
    /// <returns>A clip containing only the requested new family.</returns>
    private static SceneAnimation SignedClip(string kind, SceneCurve curve, SceneAnimationClock? clipClock, SceneAnimationClock? trackClock) => kind switch
    {
        "Euler" => new("signed", [], clock: clipClock, eulerRotationTracks: [new(0, SceneEulerOrder.Xyz, curve, Scalar(), Scalar(), trackClock)]),
        "property" => new("signed", [], clock: clipClock, propertyTracks: [new(new(ScenePropertyKind.MaterialAlpha, 0), curve, trackClock)]),
        _ => new("signed", [], clock: clipClock, morphTargetTracks: [new(0, 0, curve, trackClock)])
    };

    /// <summary>Creates one ordinary scalar payload shared by otherwise independent fixture tracks.</summary>
    /// <returns>A finite nonnegative keyed scalar curve.</returns>
    private static SceneCurve Scalar() => new(1, [0, 1], [0, 1]);

    /// <summary>Creates an exact-width material color curve.</summary>
    /// <returns>A three-component numeric vector without quaternion semantics.</returns>
    private static SceneCurve Vector() => new(3, [0], [1, 0.5f, 0.25f]);

    /// <summary>Creates one valid Euler driver with independently owned axis curves.</summary>
    /// <param name="node">The exact target node.</param>
    /// <returns>An XYZ rotation declaration.</returns>
    private static SceneEulerRotationTrack Euler(int node) => new(node, SceneEulerOrder.Xyz, Scalar(), Scalar(), Scalar());

    /// <summary>Requires rejection through actual public document validation.</summary>
    /// <param name="clip">A malformed domain or conflicting set of drivers.</param>
    private static void Reject(SceneAnimation clip) => Assert.Throws<InvalidDataException>(() => Validate(clip));

    /// <summary>Validates a complete fixture without invoking any not-yet-adopted renderer or evaluator.</summary>
    /// <param name="clip">The declarations whose structural domain is under test.</param>
    private static void Validate(SceneAnimation clip) => SceneValidation.ValidateStructure(Fixture(clip), TestContext.Current.CancellationToken);

    /// <summary>Builds two TRS placements of one two-target mesh, a matrix-only node, and explicit material/layer domains.</summary>
    /// <param name="clip">The single clip retained unchanged.</param>
    /// <returns>A compact document whose repeated labels and bindings are not identities.</returns>
    private static ModelDocument Fixture(SceneAnimation clip)
    {
        var trs = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var mesh = ScenePoseTestScenes.Triangle(targets:
            [new("same", [Vector3.Zero, Vector3.Zero, Vector3.Zero]), new("same", [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ])]);
        var replace = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero);
        var layer = new SceneTextureLayer(SceneTextureLayerRole.BaseColor, new(0, 0), SceneTextureSwizzle.Identity,
            replace, replace, Vector4.One, Vector4.One);
        var material = SceneMaterial.FromSource("same", new(Vector4.One, true, SceneLightingModel.Lambert, [layer, layer]));
        return new("fixture", "curve targets", [new("scene", [0, 1, 2])],
            [new("same", trs, meshIndex: 0), new("same", trs, meshIndex: 0), new("same", Matrix4x4.Identity)],
            [mesh], [material, new("same", Vector4.One)],
            [new("same", new SceneImageSource("fixture", new(), null, missingReason: "Structure-only source fixture."))],
            [new(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)], [clip]);
    }
}
