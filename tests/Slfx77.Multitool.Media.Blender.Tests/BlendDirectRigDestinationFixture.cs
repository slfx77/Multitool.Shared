// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>A typed two-bone source whose palette deliberately stores the child before its parent.</summary>
internal static class BlendDirectRigDestinationFixture
{
    internal static ModelDocument Source(Vector3 childPosition, float startX = 0, float stopX = 2)
    {
        var rest = new SceneGrannySrt(childPosition, Quaternion.Identity, Matrix4x4.Identity);
        var child = new SceneNode("child", new SceneGranny2Frame(rest,
            SceneGranny2TransformComponents.Translation, SceneGranny2Precision.Pc24));
        var parent = new SceneNode("parent", new SceneGranny2Frame(SceneGrannySrt.Identity,
            SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24), children: [0]);
        var position = new SceneGrannyCurve(1, 3, [0, 1], [startX, 0, 0, stopX, 0, 0]);
        var curve = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, position, null, null,
            SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc24);
        var skin = new SceneSkin("rig", [0, 1], [Matrix4x4.CreateTranslation(-childPosition), Matrix4x4.Identity], 1);
        return new ModelDocument("granny2", "native parenting", [new SceneDefinition("scene", [1])], [child, parent], [],
            skins: [skin], animations: [new SceneAnimation("move", [], matrixTracks: [new SceneMatrixTrack(1, curve)], durationSeconds: 1)],
            sourceBasis: BlendTestScenes.ZUp, units: new SceneUnits(1, SceneValueProvenance.Authored));
    }

    internal static BlendDirectRigSet Prepare(bool native = true, float localHeadY = 1,
        float startX = 0, float stopX = 2, float optionScale = 1)
    {
        var source = Source(new Vector3(0, 2, 0), startX, stopX);
        Matrix4x4[] rests = [Matrix4x4.CreateTranslation(0, 2, 0), Matrix4x4.Identity];
        var rest = new BlendDirectRigRest([1, null], [1, 1], rests, rests, Matrix4x4.CreateScale(optionScale))
        {
            NativeParenting = native ? new BlendDirectRigNativeRest(
                [Matrix4x4.CreateTranslation(0, localHeadY, 0), Matrix4x4.Identity], [1, 1]) : null
        };
        return Assert.IsType<BlendDirectRigSet>(BlendDirectRigSet.TryCreate(source, optionScale, [rest], TestContext.Current.CancellationToken));
    }
}
