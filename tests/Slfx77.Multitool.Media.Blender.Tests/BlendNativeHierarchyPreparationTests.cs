// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks the source ownership and cancellation of the matrix-controller preparation owner.</summary>
public sealed class BlendNativeHierarchyPreparationTests
{
    private static readonly int[] RootNode = [0];
    private static readonly float[] UnitTimes = [0, 1];
    private static readonly float[] LinearTranslations = [-1, 0, 2, 1, 2, 4];
    private static readonly float[] ConstantTranslation = [7, 8, 9];

    /// <summary>Construction rejects a foreign source association and cancellation before an owner can be published.</summary>
    [Fact]
    public void ForeignLayoutAndCanceledCreationAreRejected()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Document();
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var layout = BlendNativeHierarchyLayout.Create(source, RootNode, token);
        var foreignLayout = BlendNativeHierarchyLayout.Create(Document(), RootNode, token);
        var preparation = new BlendGrannySrtPreparation();

        Assert.Throws<ArgumentException>(() =>
            BlendNativeHierarchyPreparation.Create(evaluator, foreignLayout, preparation, 1, token));
        var canceled = new CancellationToken(true);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() =>
            BlendNativeHierarchyPreparation.Create(evaluator, layout, preparation, 1, canceled)).CancellationToken);
    }

    /// <summary>Builds a small original hierarchy with a direct matrix root and an ordinary child with observable rest values.</summary>
    /// <returns>A document with duplicate labels and stable original node and animation indices.</returns>
    private static ModelDocument Document()
    {
        return new ModelDocument("fixture", "coordinator source", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("same", Matrix4x4.CreateTranslation(10, 20, 30), [1]),
                new SceneNode("same", new SceneTrs(new Vector3(3, 5, 7), Quaternion.Identity, Vector3.One))
            ], [],
            animations:
            [
                LinearClip(),
                new SceneAnimation("same", [], durationSeconds: 1, events: [new SceneAnimationEvent(0, "marker")]),
                ConstantClip(0)
            ]);
    }

    /// <summary>Creates a moving ordinary channel.</summary>
    /// <returns>The exact one-second original clip.</returns>
    private static SceneAnimation LinearClip()
    {
        return new SceneAnimation("same", [], transformTracks:
            [new SceneTransformTrack(1, SceneTransformProperty.Translation, UnitTimes, LinearTranslations)],
            durationSeconds: 1);
    }

    /// <summary>Creates a held ordinary channel with an explicitly retained zero or finite playback duration.</summary>
    /// <param name="duration">The complete original playback endpoint.</param>
    /// <returns>The exact constant clip.</returns>
    private static SceneAnimation ConstantClip(float duration)
    {
        return new SceneAnimation("same", [], transformTracks:
        [
            new SceneTransformTrack(1, SceneTransformProperty.Translation, [], [],
                state: SceneAnimationChannelState.Constant,
                staticValue: ConstantTranslation)
        ], durationSeconds: duration);
    }
}
