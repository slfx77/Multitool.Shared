// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks native hierarchy ranges, graph ownership and their explicit destination-point integration.</summary>
public sealed class SceneGranny2HierarchyBoundsTests
{
    private static readonly SceneGranny2Precision[] Precisions =
        [SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc53];

    private static readonly float[] RootParameters = [-1, 0, 1];
    private static readonly int?[] ChildBeforeParentForest = [1, null, null];
    private static readonly int?[] ReorderedChain = [2, null, 1];
    private static readonly int?[] SingleRoot = [null];
    private static readonly int[] SameJoint = [0, 0, 0, 0];
    private static readonly byte[] OneByteWeight = [255, 0, 0, 0];
    private static readonly float[] OneFloatWeight = [1, 0, 0, 0];

    private static readonly int[] ParentWorldBits =
    [
        860032444, 901037505, 1065353216, 0,
        953682944, -1082130432, 901278601, 0,
        1065353215, 953677824, -1301803606, 0,
        1048653112, 1090014635, 1125790117, 1065353216
    ];

    private static readonly int[] JointWorldBits =
    [
        1065207804, 1040615199, -1274016404, 0,
        866239393, 882046832, 1065353216, 0,
        1040615197, -1082275843, 877965435, 0,
        1097146269, -1045315959, 1128563288, 1065353216
    ];

    /// <summary>Every native flag path respects arbitrary input order, independent roots and the shared explicit root parent.</summary>
    /// <param name="flags">The complete admitted native component mask.</param>
    [Theory]
    [InlineData((SceneGranny2TransformComponents)0)]
    [InlineData((SceneGranny2TransformComponents)1)]
    [InlineData((SceneGranny2TransformComponents)2)]
    [InlineData((SceneGranny2TransformComponents)3)]
    [InlineData((SceneGranny2TransformComponents)4)]
    [InlineData((SceneGranny2TransformComponents)5)]
    [InlineData((SceneGranny2TransformComponents)6)]
    [InlineData((SceneGranny2TransformComponents)7)]
    public void ChildBeforeParentAndDisjointRootsKeepNativeDispatch(SceneGranny2TransformComponents flags)
    {
        var token = TestContext.Current.CancellationToken;
        var root = Root(.5f);
        root.M14 = root.M24 = root.M34 = BitConverter.Int32BitsToSingle(int.MinValue);
        foreach (var precision in Precisions)
        {
            var child = Frame(flags, precision, -2);
            var firstRoot = Frame(flags, precision, 1);
            var otherRoot = Frame(flags, precision, 4);
            SceneGranny2FrameBounds[] frames =
            [
                SceneGranny2FrameBounds.FromFrame(child, token), SceneGranny2FrameBounds.FromFrame(firstRoot, token),
                SceneGranny2FrameBounds.FromFrame(otherRoot, token)
            ];
            var worlds = SceneGranny2TransformBounds.ComposeWorlds(frames, ChildBeforeParentForest,
                SceneAffineMatrixEnvelope.FromMatrix(root), token);
            var parentWorld = firstRoot.ComposeWorld(root, token);
            AssertExact(child.ComposeWorld(parentWorld, token), worlds[0]);
            AssertExact(parentWorld, worlds[1]);
            AssertExact(otherRoot.ComposeWorld(root, token), worlds[2]);

            var implicitIdentity = SceneGranny2TransformBounds.ComposeWorlds(frames, ChildBeforeParentForest,
                cancellationToken: token);
            var explicitIdentity = SceneGranny2TransformBounds.ComposeWorlds(frames, ChildBeforeParentForest,
                SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity), token);
            AssertExact(firstRoot.ComposeWorld(Matrix4x4.Identity, token), implicitIdentity[1]);
            for (var index = 0; index < frames.Length; index++)
            {
                Assert.Equal(explicitIdentity[index].Components, implicitIdentity[index].Components);
            }
        }
    }

    /// <summary>A reversed two-node hierarchy retains independently captured original Box09 world bits.</summary>
    [Fact]
    public void CapturedBox09HierarchyKeepsOriginalWorldBits()
    {
        // SceneRigidSkinNativeMatrixTests retains these LcpNativeVertex03 sample 1 matrices:
        // original Granny 2.4.0.10, PC24, idle t=0, identity actor root. No new native capture is performed.
        var token = TestContext.Current.CancellationToken;
        var local = new SceneGrannySrt(
            new Vector3(Float(1110000320), Float(1106236681), Float(1096878476)),
            new Quaternion(Float(-1091658970), Float(-1091658951), Float(-1089985420), Float(1057498238)),
            Matrix4x4.Identity);
        var child = SceneGranny2FrameBounds.FromFrame(new SceneGranny2Frame(local,
            SceneGranny2TransformComponents.Translation | SceneGranny2TransformComponents.Rotation,
            SceneGranny2Precision.Pc24), token);
        var parent = SceneGranny2FrameBounds.FromFrame(new SceneGranny2Frame(SceneGrannySrt.Identity,
            SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24), token);
        var worlds = SceneGranny2TransformBounds.ComposeWorlds([child, parent], [1, null],
            SceneAffineMatrixEnvelope.FromMatrix(Matrix(ParentWorldBits)), token);
        AssertExact(Matrix(JointWorldBits), worlds[0]);
        AssertExact(Matrix(ParentWorldBits), worlds[1]);
    }

    /// <summary>Three real source tracks and an independently varying root remain enclosed after native parent composition.</summary>
    /// <param name="precision">The source sampling and matrix precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void SampledChainWithVariableRootRemainsEnclosed(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var leaf = Source(precision, 2, (SceneGranny2TransformComponents)7);
        var root = Source(precision, -1, (SceneGranny2TransformComponents)3);
        var middle = Source(precision, .5f, SceneGranny2TransformComponents.Translation);
        SceneGranny2FrameBounds[] frames =
        [
            SceneGranny2SrtBounds.Enclose(leaf, .25f, .3f, token),
            SceneGranny2SrtBounds.Enclose(root, .25f, .3f, token),
            SceneGranny2SrtBounds.Enclose(middle, .25f, .3f, token)
        ];
        var worlds = SceneGranny2TransformBounds.ComposeWorlds(frames, ReorderedChain, RootEnvelope(), token);
        for (var sample = 0; sample <= 32; sample++)
        {
            var seconds = (float)(.25 + (.3f - .25) * sample / 32);
            foreach (var rootParameter in RootParameters)
            {
                var rootWorld = root.SampleFrame(seconds, token).ComposeWorld(Root(rootParameter), token);
                var middleWorld = middle.SampleFrame(seconds, token).ComposeWorld(rootWorld, token);
                var leafWorld = leaf.SampleFrame(seconds, token).ComposeWorld(middleWorld, token);
                AssertContains(rootWorld, worlds[1]);
                AssertContains(middleWorld, worlds[2]);
                AssertContains(leafWorld, worlds[0]);
            }
        }
    }

    /// <summary>A long reversed chain completes without recursive traversal or changing original result indices.</summary>
    [Fact]
    public void LongChildFirstChainRetainsEveryOriginalIndex()
    {
        const int count = 4096;
        var token = TestContext.Current.CancellationToken;
        var local = new SceneGranny2Frame(new SceneGrannySrt(Vector3.UnitX, Quaternion.Identity, Matrix4x4.Identity),
            SceneGranny2TransformComponents.Translation, SceneGranny2Precision.Pc53);
        var shared = SceneGranny2FrameBounds.FromFrame(local, token);
        var frames = new SceneGranny2FrameBounds[count];
        Array.Fill(frames, shared);
        var parents = new int?[count];
        for (var index = 0; index < count - 1; index++)
        {
            parents[index] = index + 1;
        }

        var result = SceneGranny2TransformBounds.ComposeWorlds(frames, parents, cancellationToken: token);
        Assert.Equal(count, result.Count);
        for (var index = 0; index < count; index++)
        {
            AssertExact(Matrix4x4.CreateTranslation(count - index, 0, 0), result[index]);
        }

        Assert.Equal(count - 1, parents[^2]);
        Assert.Null(parents[^1]);
        Assert.Same(shared, frames[0]);
    }

    /// <summary>Malformed graphs and excessive counts refuse the whole hierarchy before a partial result can escape.</summary>
    [Fact]
    public void InvalidGraphsAndBudgetRemainRejected()
    {
        var token = TestContext.Current.CancellationToken;
        var frame = SceneGranny2FrameBounds.FromFrame(Frame(SceneGranny2TransformComponents.None,
            SceneGranny2Precision.Pc53, 0), token);
        Assert.Empty(SceneGranny2TransformBounds.ComposeWorlds([], [], cancellationToken: token));
        Assert.Throws<ArgumentNullException>(() =>
            SceneGranny2TransformBounds.ComposeWorlds(null!, [], cancellationToken: token));
        Assert.Throws<ArgumentNullException>(() =>
            SceneGranny2TransformBounds.ComposeWorlds([], null!, cancellationToken: token));
        Assert.Throws<ArgumentException>(() =>
            SceneGranny2TransformBounds.ComposeWorlds([frame], [], cancellationToken: token));
        Assert.Throws<ArgumentException>(() =>
            SceneGranny2TransformBounds.ComposeWorlds([null!], SingleRoot, cancellationToken: token));
        Assert.Throws<ArgumentException>(() =>
            SceneGranny2TransformBounds.ComposeWorlds([frame], [-1], cancellationToken: token));
        Assert.Throws<ArgumentException>(() =>
            SceneGranny2TransformBounds.ComposeWorlds([frame], [1], cancellationToken: token));
        Assert.Throws<ArgumentException>(() =>
            SceneGranny2TransformBounds.ComposeWorlds([frame], [0], cancellationToken: token));
        Assert.Throws<ArgumentException>(() =>
            SceneGranny2TransformBounds.ComposeWorlds([frame, frame], [1, 0], cancellationToken: token));
        Assert.Throws<ArgumentException>(() =>
            SceneGranny2TransformBounds.ComposeWorlds([frame, frame, frame], [null, 2, 1], cancellationToken: token));
        var excessive = new SceneGranny2FrameBounds[SceneHierarchyArithmeticCertificate.MaximumNodes + 1];
        Array.Fill(excessive, frame);
        var parents = new int?[excessive.Length];
        Assert.Throws<NotSupportedException>(() => SceneGranny2TransformBounds.ComposeWorlds(excessive, parents,
            cancellationToken: token));
    }

    /// <summary>Cancellation preserves read-only inputs and returned matrices remain immutable after owner arrays change.</summary>
    [Fact]
    public void CancellationAndInputOwnershipDoNotAlterPublishedWorlds()
    {
        var token = TestContext.Current.CancellationToken;
        var local = Frame(SceneGranny2TransformComponents.Translation, SceneGranny2Precision.Pc53, 1);
        var original = SceneGranny2FrameBounds.FromFrame(local, token);
        SceneGranny2FrameBounds[] ownedFrames = [original];
        int?[] ownedParents = [null];
        var frames = Array.AsReadOnly(ownedFrames);
        var parents = Array.AsReadOnly(ownedParents);
        var canceled = new CancellationToken(true);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() =>
            SceneGranny2TransformBounds.ComposeWorlds(frames, parents, cancellationToken: canceled)).CancellationToken);
        Assert.Same(original, ownedFrames[0]);
        Assert.Null(ownedParents[0]);
        var result = SceneGranny2TransformBounds.ComposeWorlds(frames, parents, cancellationToken: token);
        ownedFrames[0] = SceneGranny2FrameBounds.FromFrame(Frame(SceneGranny2TransformComponents.None,
            SceneGranny2Precision.Pc24, 99), token);
        ownedParents[0] = 0;
        AssertExact(local.ComposeWorld(Matrix4x4.Identity, token), Assert.Single(result));
        Assert.Throws<NotSupportedException>(() =>
            Assert.IsAssignableFrom<IList<SceneAffineMatrixEnvelope>>(result).Clear());
        Assert.Throws<NotSupportedException>(() =>
            Assert.IsAssignableFrom<IList<Bound>>(result[0].Components)[12] = Bound.Exact(99));
    }

    /// <summary>
    ///     Authoritative hierarchy and palette ranges feed qualified source point comparison without becoming stored-pose
    ///     evidence.
    /// </summary>
    /// <param name="precision">The actual native source precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void NativeHierarchyAndPaletteRangesEncloseDestinationPointDifferences(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source(precision, 1, (SceneGranny2TransformComponents)7);
        var localRange = SceneGranny2SrtBounds.Enclose(source, .25f, .3f, token);
        var worlds = SceneGranny2TransformBounds.ComposeWorlds([localRange], SingleRoot, RootEnvelope(), token);
        var writtenWorld = source.SampleFrame(.275f, token).ComposeWorld(Root(0), token);
        var destination = new SceneHierarchyDestinationNode(null, [SceneAffineMatrixEnvelope.FromMatrix(writtenWorld)]);
        var hierarchy =
            SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(worlds, [destination], cancellationToken: token);
        Assert.Equal(worlds[0].Components, hierarchy[0].SourceDocumentWorld.Components);
        Assert.Equal(worlds[0].Components, hierarchy[0].SourceDocumentRuntimeWorld.Components);
        foreach (var error in hierarchy[0].SourceDocumentArithmeticErrors)
        {
            Assert.Equal(0, error);
        }

        var inverseBind = Matrix4x4.CreateTranslation(.25f, -.5f, .125f);
        var nativePaletteRange = SceneGranny2TransformBounds.ComposeSkinMatrix(inverseBind, worlds[0],
            source.Components, precision, token);
        var palettes = SceneSkinPositionCertificate.PrepareSourcePalettes(hierarchy, [inverseBind],
            [nativePaletteRange],
            cancellationToken: token);
        Assert.Equal(nativePaletteRange.Components, palettes.Joint(0).SourceRuntime.Components);
        var position = new Vector3(.5f, -.25f, 1);
        var proof = SceneSkinPositionCertificate.EncloseGranny2Ranges(palettes, SameJoint, OneByteWeight,
            OneFloatWeight, position, token);
        Assert.True(double.IsFinite(proof.MaximumEuclideanDisplacement));
        Assert.Throws<NotSupportedException>(() => SceneSkinPositionCertificate.EncloseGranny2Stored(palettes,
            SameJoint, OneByteWeight, OneFloatWeight, position, token));
        var writtenPoint = Vector3.Transform(position, inverseBind * writtenWorld);
        for (var sample = 0; sample <= 32; sample++)
        {
            var seconds = (float)(.25 + (.3f - .25) * sample / 32);
            foreach (var rootParameter in RootParameters)
            {
                var frame = source.SampleFrame(seconds, token);
                var actualWorld = frame.ComposeWorld(Root(rootParameter), token);
                var actualPalette = frame.ComposeSkinMatrix(inverseBind, actualWorld, token);
                var originalPoint = SceneGranny2SkinMath.TransformPosition(position, SameJoint, OneByteWeight,
                    [actualPalette], token);
                AssertPointDifference(originalPoint, writtenPoint, proof);
            }
        }
    }

    /// <summary>
    ///     Public source-range adapters reject null entries and non-Float32 ranges instead of quietly publishing
    ///     unbounded evidence.
    /// </summary>
    [Fact]
    public void SourceRangeAdapterAdmissionRemainsExplicit()
    {
        var token = TestContext.Current.CancellationToken;
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var destination = new SceneHierarchyDestinationNode(null, [identity]);
        var lanes = identity.Components.ToArray();
        lanes[12] = Bound.FromBounds(0, (double)float.MaxValue * 2);
        var outsideStorage = new SceneAffineMatrixEnvelope(lanes);
        Assert.Throws<ArgumentNullException>(() =>
            SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(null!, [], cancellationToken: token));
        Assert.Throws<ArgumentException>(() =>
            SceneHierarchyArithmeticCertificate.EncloseSourceWorlds([identity], [], cancellationToken: token));
        Assert.Throws<ArgumentException>(() =>
            SceneHierarchyArithmeticCertificate.EncloseSourceWorlds([null!], [destination], cancellationToken: token));
        Assert.Throws<NotSupportedException>(() =>
            SceneHierarchyArithmeticCertificate.EncloseSourceWorlds([outsideStorage], [destination],
                cancellationToken: token));
        var hierarchy =
            SceneHierarchyArithmeticCertificate.EncloseSourceWorlds([identity], [destination],
                cancellationToken: token);
        Assert.Throws<ArgumentException>(() =>
            SceneSkinPositionCertificate.PrepareSourcePalettes(hierarchy, [Matrix4x4.Identity], [],
                cancellationToken: token));
        Assert.Throws<ArgumentException>(() =>
            SceneSkinPositionCertificate.PrepareSourcePalettes(hierarchy, [Matrix4x4.Identity], [null!],
                cancellationToken: token));
        Assert.Throws<NotSupportedException>(() => SceneSkinPositionCertificate.PrepareSourcePalettes(hierarchy,
            [Matrix4x4.Identity], [outsideStorage], cancellationToken: token));
        var canceled = new CancellationToken(true);
        Assert.Throws<OperationCanceledException>(() =>
            SceneHierarchyArithmeticCertificate.EncloseSourceWorlds([identity], [destination],
                cancellationToken: canceled));
        Assert.Throws<OperationCanceledException>(() => SceneSkinPositionCertificate.PrepareSourcePalettes(hierarchy,
            [Matrix4x4.Identity], [identity], cancellationToken: canceled));
    }

    /// <summary>Creates a finite nonunit frame so component presence cannot be inferred from identity-valued fields.</summary>
    /// <param name="flags">The retained native dispatch mask.</param>
    /// <param name="precision">The explicit source arithmetic precision.</param>
    /// <param name="offset">A distinct local translation fixture coordinate.</param>
    /// <returns>The unchanged original-style frame.</returns>
    private static SceneGranny2Frame Frame(SceneGranny2TransformComponents flags, SceneGranny2Precision precision,
        float offset)
    {
        return new SceneGranny2Frame(new SceneGrannySrt(new Vector3(offset, .25f, -2),
            new Quaternion(.1f, -.2f, .3f, .75f),
            new Matrix4x4(-1, .25f, 0, 0, .125f, 1.5f, -.25f, 0, 0, .125f, 2, 0, 0, 0, 0, 1)), flags, precision);
    }

    /// <summary>Creates optional original source channels for actual pose sampling and interval generation.</summary>
    /// <param name="precision">The explicit binding and sampling precision.</param>
    /// <param name="offset">A source position offset distinguishing hierarchy levels.</param>
    /// <param name="flags">The actual channel-presence mask.</param>
    /// <returns>A bounded linear source with a stable selector over the test window.</returns>
    private static SceneGranny2SrtCurve Source(SceneGranny2Precision precision, float offset,
        SceneGranny2TransformComponents flags)
    {
        var translation = (flags & SceneGranny2TransformComponents.Translation) == 0
            ? null
            : new SceneGrannyCurve(1, 3, [0, 1], [offset, -.5f, 1, offset + .5f, .25f, 2]);
        var rotation = (flags & SceneGranny2TransformComponents.Rotation) == 0
            ? null
            : new SceneGrannyCurve(1, 4, [0, 1], [0, 0, 0, 1, .1f, -.2f, .15f, .95f]);
        SceneGrannyCurve[]? rows = (flags & SceneGranny2TransformComponents.ScaleShear) == 0
            ? null
            :
            [
                new SceneGrannyCurve(1, 3, [0, 1], [-1, .125f, 0, -1.5f, .25f, .125f]),
                new SceneGrannyCurve(1, 3, [0, 1], [0, 1.5f, -.125f, .125f, 2, .25f]),
                new SceneGrannyCurve(1, 3, [0, 1], [.125f, 0, 1, .25f, -.125f, .75f])
            ];
        return new SceneGranny2SrtCurve(SceneGrannySrt.Identity, translation, rotation, rows, precision, precision,
            TestContext.Current.CancellationToken);
    }

    /// <summary>Provides a dyadic external root varying basis and translation independently from source clocks.</summary>
    /// <param name="parameter">A value from minus one to one.</param>
    /// <returns>A finite affine root matrix.</returns>
    private static Matrix4x4 Root(float parameter)
    {
        return new Matrix4x4(
            1 + .125f * parameter, .25f, 0, 0, -.125f, 1.5f, .125f, 0,
            0, -.25f, 1 - .125f * parameter, 0, 2 + parameter, -1 + .25f * parameter, 3, 1);
    }

    /// <summary>Encloses the root fixture by its monotone exact endpoint lanes.</summary>
    /// <returns>A finite affine range for every root parameter.</returns>
    private static SceneAffineMatrixEnvelope RootEnvelope()
    {
        var first = Values(Root(-1));
        var last = Values(Root(1));
        var bounds = new Bound[16];
        for (var lane = 0; lane < bounds.Length; lane++)
        {
            bounds[lane] = Bound.FromBounds(Math.Min(first[lane], last[lane]), Math.Max(first[lane], last[lane]));
        }

        return new SceneAffineMatrixEnvelope(bounds);
    }

    /// <summary>Checks qualified point differences against the complete published coordinate and Euclidean bounds.</summary>
    /// <param name="source">One actual finite native source position.</param>
    /// <param name="destination">One ordinary stored destination position.</param>
    /// <param name="proof">The range comparison, which makes no whole-domain-definedness claim.</param>
    private static void AssertPointDifference(Vector3 source, Vector3 destination, SceneHierarchyPositionError proof)
    {
        double[] differences =
            [(double)source.X - destination.X, (double)source.Y - destination.Y, (double)source.Z - destination.Z];
        var squared = 0d;
        for (var axis = 0; axis < differences.Length; axis++)
        {
            Assert.InRange(Math.Abs(differences[axis]), 0, proof.MaximumAbsoluteAxisErrors[axis]);
            squared += differences[axis] * differences[axis];
        }

        Assert.InRange(Math.Sqrt(squared), 0, proof.MaximumEuclideanDisplacement);
    }

    /// <summary>Checks exact widened source bits at both singleton endpoints, retaining signed zeros.</summary>
    /// <param name="expected">The independent captured or actual runtime matrix.</param>
    /// <param name="actual">The complete hierarchy output range.</param>
    private static void AssertExact(Matrix4x4 expected, SceneAffineMatrixEnvelope actual)
    {
        var values = Values(expected);
        for (var lane = 0; lane < values.Length; lane++)
        {
            var bits = BitConverter.DoubleToInt64Bits(values[lane]);
            Assert.Equal(bits, BitConverter.DoubleToInt64Bits(actual.Components[lane].Low));
            Assert.Equal(bits, BitConverter.DoubleToInt64Bits(actual.Components[lane].High));
        }
    }

    /// <summary>Compares actual successful native runtime outputs with their component enclosures.</summary>
    /// <param name="sample">The independently evaluated source world.</param>
    /// <param name="envelope">The complete finite output range.</param>
    private static void AssertContains(Matrix4x4 sample, SceneAffineMatrixEnvelope envelope)
    {
        var values = Values(sample);
        for (var lane = 0; lane < values.Length; lane++)
        {
            Assert.True(double.IsFinite(envelope.Components[lane].Low));
            Assert.True(double.IsFinite(envelope.Components[lane].High));
            Assert.InRange(values[lane], envelope.Components[lane].Low, envelope.Components[lane].High);
        }
    }

    /// <summary>Reads every stored affine matrix lane without introducing new matrix arithmetic.</summary>
    /// <param name="value">The complete row-vector matrix.</param>
    /// <returns>Sixteen lanes in M11 through M44 order.</returns>
    private static float[] Values(Matrix4x4 value)
    {
        return
        [
            value.M11, value.M12, value.M13, value.M14, value.M21, value.M22, value.M23, value.M24,
            value.M31, value.M32, value.M33, value.M34, value.M41, value.M42, value.M43, value.M44
        ];
    }

    /// <summary>Restores a captured matrix from retained Float32 bits without layout conversion.</summary>
    /// <param name="bits">The original sixteen row-major lane encodings.</param>
    /// <returns>The unchanged native scene matrix.</returns>
    private static Matrix4x4 Matrix(int[] bits)
    {
        return new Matrix4x4(
            Float(bits[0]), Float(bits[1]), Float(bits[2]), Float(bits[3]),
            Float(bits[4]), Float(bits[5]), Float(bits[6]), Float(bits[7]),
            Float(bits[8]), Float(bits[9]), Float(bits[10]), Float(bits[11]),
            Float(bits[12]), Float(bits[13]), Float(bits[14]), Float(bits[15]));
    }

    /// <summary>Decodes one retained original scalar without decimal conversion.</summary>
    /// <param name="bits">The original IEEE binary32 encoding.</param>
    /// <returns>The exact stored Float32 value.</returns>
    private static float Float(int bits)
    {
        return BitConverter.Int32BitsToSingle(bits);
    }
}
