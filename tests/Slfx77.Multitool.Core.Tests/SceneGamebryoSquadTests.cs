// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ScenePoseTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks reader-supplied Squad controls against retained RE-24 PC engine output bits and publication boundaries.</summary>
public sealed class SceneGamebryoSquadTests
{
    /// <summary>All three nested normalizations reproduce independent GECK x87-24 engine receipts.</summary>
    /// <param name="timeBits">The source sample's exact Float32 bits.</param>
    /// <param name="wBits">The engine's FastNormalized W bits before sequence normalization.</param>
    /// <param name="xBits">The engine's FastNormalized X bits before sequence normalization.</param>
    [Theory]
    [InlineData(0u, 3212831170u, 0u)]
    [InlineData(1032358025u, 3212113129u, 1049926568u)]
    [InlineData(1040746633u, 3207918905u, 1060435257u)]
    public void PcFastNormalizeMatchesEngineReceipt(uint timeBits, uint wBits, uint xBits)
    {
        // RE-24 re24_oracle.json control sneak2hhattackspin.kf block85,
        // source SHA256 57af689067e526dd7a3af20f9769e7b3bcb4deb0a9de266ed177f14ec928241c.
        // These output literals came from emulated engine machine code, not this sampler.
        var track = ReceiptTrack();
        var token = TestContext.Current.CancellationToken;
        SceneValidation.ValidateStructure(Source(track), token);
        var raw = SceneGamebryoSquad.Sample(track, F(timeBits), token);
        Assert.Equal(wBits, BitConverter.SingleToUInt32Bits(raw.W));
        Assert.Equal(xBits, BitConverter.SingleToUInt32Bits(raw.X));
        Assert.Equal(0u, BitConverter.SingleToUInt32Bits(raw.Y));
        Assert.Equal(0u, BitConverter.SingleToUInt32Bits(raw.Z));
        var rotation = ScenePoseChannel.SampleRotation(track, F(timeBits), token);
        Assert.InRange(rotation.Length(), .9999999f, 1.0000001f);
        Assert.True(rotation.W < 0); // No source sign-chain repair inside Shared.
    }

    /// <summary>A key in a longer track ends the preceding segment, matching the two-key endpoint calculation.</summary>
    [Fact]
    public void InternalKeyUsesPrecedingSegment()
    {
        var first = ReceiptTrack();
        var extended = Track([.. first.Times, .4f], [.. first.Values, 0, 0, 0, 2, 0, 0, 0, 1, 0, 0, 0, 3]);
        var token = TestContext.Current.CancellationToken;
        var expected = SceneGamebryoSquad.Sample(first, first.Times[1], token);
        var actual = SceneGamebryoSquad.Sample(extended, first.Times[1], token);
        Assert.Equal(expected, actual);
        // Resampling in either direction must not rely on an engine-style mutable cached key index.
        _ = SceneGamebryoSquad.Sample(extended, .3f, token);
        Assert.Equal(actual, SceneGamebryoSquad.Sample(extended, first.Times[1], token));
        // Previous-segment Float32 p + 1*(q-p) loses q.W=1e-8 when p.W=1.
        // Starting the next segment at zero retains it, making this a segment-choice discriminator.
        var sensitive = Track([0, 1, 2],
        [
            0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1,
            .5f, 0, 0, 1e-8f, .5f, 0, 0, 1e-8f, .5f, 0, 0, 1e-8f,
            .5f, 0, 0, 1e-8f, .5f, 0, 0, 1e-8f, .5f, 0, 0, 1e-8f
        ]);
        Assert.Equal(0, SceneGamebryoSquad.Sample(sensitive, 1, token).W);
        var next = Track([1, 2], sensitive.Values.Skip(12).ToArray());
        Assert.True(SceneGamebryoSquad.Sample(next, 1, token).W > 0);
    }

    /// <summary>
    ///     Raw nonunit controls survive validation and source retargeting, and held/single-key samples skip
    ///     FastNormalize.
    /// </summary>
    [Fact]
    public void RawAmplitudesAndSingleKeyArePreserved()
    {
        var track = Track([5], [0, 0, 0, .75f, .25f, .5f, -.75f, 1.25f, 0, 0, 0, 1.5f]);
        var source = Source(track);
        var token = TestContext.Current.CancellationToken;
        SceneValidation.ValidateStructure(source, token);
        var expected = new Quaternion(.25f, .5f, -.75f, 1.25f);
        foreach (var time in new float[] { 0, 5, 10 })
        {
            Assert.Equal(expected, SceneGamebryoSquad.Sample(track, time, token));
        }

        var retargeted = track.WithNodeIndex(4);
        Assert.Same(track.Values, retargeted.Values);
        Assert.Equal(SceneGamebryoSquadPolicy.PcFloat32, retargeted.GamebryoSquadPolicy);
        var endpoints = ReceiptTrack();
        Assert.Equal(new Quaternion(F(2147483648u), F(2147483648u), F(2147483648u), -1),
            SceneGamebryoSquad.Sample(endpoints, -1, token));
        Assert.Equal(new Quaternion(F(1060439283u), F(2147483648u), F(2147483648u), F(3207922931u)),
            SceneGamebryoSquad.Sample(endpoints, 1, token));
    }

    /// <summary>
    ///     Incoming/key/outgoing slots are quaternion values, so zero and nonfinite inner points cannot masquerade as
    ///     tangents.
    /// </summary>
    /// <param name="slot">The incoming, key or outgoing quaternion ordinal.</param>
    /// <param name="w">An invalid quaternion with zero XYZ.</param>
    [Theory]
    [InlineData(0, 0f)]
    [InlineData(1, 0f)]
    [InlineData(2, 0f)]
    [InlineData(0, float.NaN)]
    [InlineData(2, float.PositiveInfinity)]
    public void EveryQuaternionSlotRequiresFiniteNonzeroValues(int slot, float w)
    {
        float[] values = [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1];
        values[slot * 4 + 3] = w;
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(Source(Track([0], values)), TestContext.Current.CancellationToken));
    }

    /// <summary>An omitted, unknown or misplaced policy cannot silently choose a normalization implementation.</summary>
    [Fact]
    public void PolicyIsExplicitAndSpecificToSquad()
    {
        var values = ReceiptTrack().Values;
        foreach (var policy in new SceneGamebryoSquadPolicy?[] { null, (SceneGamebryoSquadPolicy)99 })
        {
            var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 1], values,
                SceneInterpolation.GamebryoSquad, gamebryoSquadPolicy: policy);
            Assert.Throws<InvalidDataException>(() =>
                SceneValidation.ValidateStructure(Source(track), TestContext.Current.CancellationToken));
        }

        var ordinary = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0], [0, 0, 0, 1],
            gamebryoSquadPolicy: SceneGamebryoSquadPolicy.PcFloat32);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(Source(ordinary), TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     The Xbox 360 estimate policy samples the unit-normalization center, the RE-24 Float32 order with each factor
    ///     <c>1f / MathF.Sqrt(s)</c>, and the pose evaluator now prepares it and publishes that center normalized. Control:
    ///     the PC
    ///     policy on identical values returns its Blow FastNormalize receipt bits instead, so the policy selects the formula
    ///     and
    ///     neither is substituted for the other.
    /// </summary>
    /// <param name="timeBits">The source sample's exact Float32 bits, the receipt's three times.</param>
    /// <param name="wBits">The center's W bits.</param>
    /// <param name="xBits">The center's X bits.</param>
    /// <param name="pcWBits">The PC engine receipt's W bits at the same time.</param>
    /// <remarks>
    ///     The center literals come from an independent numpy Float32 model of the RE-24 operation order with each
    ///     factor <c>float32(1) / sqrt(float32 s)</c> (TestOutput/gap-impl-20260927/x360-squad); the same model's Blow branch
    ///     reproduces
    ///     the three PC receipt observations of <see cref="PcFastNormalizeMatchesEngineReceipt" /> bit for bit.
    /// </remarks>
    [Theory]
    [InlineData(0u, 3212836864u, 0u, 3212831170u)]
    [InlineData(1032358025u, 3212114443u, 1049927730u, 3212113129u)]
    [InlineData(1040746633u, 3207922932u, 1060439284u, 3207918905u)]
    public void XboxPolicySamplesTheUnitNormalizationCenter(uint timeBits, uint wBits, uint xBits, uint pcWBits)
    {
        var pc = ReceiptTrack();
        var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, pc.Times, pc.Values,
            SceneInterpolation.GamebryoSquad, gamebryoSquadPolicy: SceneGamebryoSquadPolicy.Xbox360Estimate);
        var token = TestContext.Current.CancellationToken;
        var source = Source(track);
        SceneValidation.ValidateStructure(source, token);

        var raw = SceneGamebryoSquad.Sample(track, F(timeBits), token);
        Assert.Equal(wBits, BitConverter.SingleToUInt32Bits(raw.W));
        Assert.Equal(xBits, BitConverter.SingleToUInt32Bits(raw.X));
        Assert.Equal(0u, BitConverter.SingleToUInt32Bits(raw.Y));
        Assert.Equal(0u, BitConverter.SingleToUInt32Bits(raw.Z));
        // Control: the PC policy on the same values is the Blow formula, whose engine receipt differs from the center.
        var blow = SceneGamebryoSquad.Sample(pc, F(timeBits), token);
        Assert.Equal(pcWBits, BitConverter.SingleToUInt32Bits(blow.W));
        Assert.NotEqual(wBits, pcWBits);

        // Admission: the evaluator that used to refuse this policy prepares the document and publishes the normalized center.
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, F(timeBits), token);
        Assert.Equal(1, pose.Version);
        var rotation = ScenePoseChannel.SampleRotation(track, F(timeBits), token);
        Assert.InRange(rotation.Length(), .9999999f, 1.0000001f);
        Assert.True(rotation.W < 0); // No source sign-chain repair inside Shared.
        var length = Math.Sqrt((double)raw.X * raw.X + (double)raw.Y * raw.Y + (double)raw.Z * raw.Z +
                               (double)raw.W * raw.W);
        Assert.InRange(Math.Abs(rotation.W - raw.W / length), 0, 1e-6);
        Assert.InRange(Math.Abs(rotation.X - raw.X / length), 0, 1e-6);
    }

    /// <summary>Cancellation and a zero nested quaternion leave the complete previously published pose intact.</summary>
    [Fact]
    public void CancellationAndDegenerateIntermediateDoNotPublish()
    {
        var track = Track([0, 1], [
            0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1,
            0, 0, 0, 1, 0, 0, 0, -1, 0, 0, 0, 1
        ]);
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(Source(track), token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, 0, token);
        var previous = pose.GetWorldPositions(0).ToArray();
        Assert.Throws<ArithmeticException>(() => evaluator.EvaluateClip(pose, 0, .5f, token));
        Assert.Equal(1, pose.Version);
        Assert.Equal(previous, pose.GetWorldPositions(0).ToArray());
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => evaluator.EvaluateClip(pose, 0, 1, cancellation.Token));
        Assert.Equal(1, pose.Version);
        evaluator.EvaluateClip(pose, 0, 1, token);
        Assert.Equal(2, pose.Version);
    }

    /// <summary>Float32 denominator overflow is reported rather than turning a valid signed interval into a zero fraction.</summary>
    [Fact]
    public void FloatTimeOverflowIsExplicit()
    {
        var track = Track([-float.MaxValue, float.MaxValue], ReceiptTrack().Values.ToArray());
        Assert.Throws<ArithmeticException>(() =>
            SceneGamebryoSquad.Sample(track, 0, TestContext.Current.CancellationToken));
    }

    /// <summary>Creates the first two independently recorded keys and inner points, converting receipt WXYZ to XYZW only.</summary>
    /// <returns>The preserved RE-24 source track.</returns>
    private static SceneTransformTrack ReceiptTrack()
    {
        return Track([0, F(1040746633u)],
        [
            F(2147483648u), F(2147483648u), F(2147483648u), F(3212836864u),
            F(2147483648u), F(2147483648u), F(2147483648u), F(3212836864u),
            F(3200511766u), 0, 0, F(3211559774u),
            F(1060439283u), F(2147483648u), 0, F(3207922931u),
            F(1060439283u), F(2147483648u), F(2147483648u), F(3207922931u),
            F(1060439283u), F(2147483648u), F(2147483648u), F(3207922931u)
        ]);
    }

    /// <summary>Constructs an explicit PC track without any reader derivation or input normalization.</summary>
    /// <param name="times">Source key times.</param>
    /// <param name="values">Incoming/key/outgoing quaternion triples.</param>
    /// <returns>The immutable source track.</returns>
    private static SceneTransformTrack Track(float[] times, float[] values)
    {
        return new SceneTransformTrack(0, SceneTransformProperty.Rotation, times, values,
            SceneInterpolation.GamebryoSquad,
            gamebryoSquadPolicy: SceneGamebryoSquadPolicy.PcFloat32);
    }

    /// <summary>Places a track on one explicitly authored triangle transform.</summary>
    /// <param name="track">The exact source rotation declaration.</param>
    /// <returns>A document suitable for structural validation and pose publication.</returns>
    private static ModelDocument Source(SceneTransformTrack track)
    {
        return Single([new SceneAnimation("squad", [], transformTracks: [track])]);
    }

    /// <summary>Reinterprets an independent receipt's Float32 bits without decimal conversion.</summary>
    /// <param name="bits">The original IEEE754 payload.</param>
    /// <returns>The exact recorded float.</returns>
    private static float F(uint bits)
    {
        return BitConverter.UInt32BitsToSingle(bits);
    }
}
