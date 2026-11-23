// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using S = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Compares the original and direct-bone positions at the same instant inside an admitted interval.</summary>
internal static class BlendDirectRigMotion
{
    internal static SceneGranny2SkinMotion? TryPrepare(BlendDirectRigDestinationWindow destination,
        SceneSourcePoseEnclosure source, Action<int> charge, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var local = destination.Local;
        if (source.StartSeconds >= source.StopSeconds || local.SourceClip is not { } clip)
        {
            return null;
        }
        if (!ReferenceEquals(destination.Binding.Set.Source, source.Document) || source.AnimationIndex != clip ||
            !local.StartSeconds.Equals(source.StartSeconds) || !local.StopSeconds.Equals(source.StopSeconds))
        {
            throw new ArgumentException("Direct motion must use the original document, clip and time interval.", nameof(source));
        }

        var jointCount = local.Evaluator.JointCount;
        var allJoints = source.Document.Skins.Sum(static skin => (long)skin.JointNodeIndices.Count);
        // Two three-phase palettes and one transient native pose hierarchy accompany the source graph.
        var bytes = source.Document.Nodes.Count * 5_632L + allJoints * 2_688L + jointCount * 8_192L + 196_608;
        if (bytes > SceneGranny2AnimationSampling.MaximumWorkingBytes)
        {
            return null;
        }
        var first = source.StartSeconds;
        var last = source.StopSeconds;
        var skin = destination.Binding.Candidate.SkinIndex;
        var original = new S[3][];
        var written = new S[3][];
        for (var phase = 0; phase < written.Length; phase++)
        {
            var seconds = phase switch
            {
                SceneSourcePoseTaylor.Full => B.FromBounds(first, last),
                SceneSourcePoseTaylor.Start => B.Exact(first),
                _ => B.Exact(last)
            };
            charge(checked(jointCount * 8));
            try
            {
                var properties = local.Evaluator.TryEncloseMotion(local, seconds, token);
                if (properties is null)
                {
                    return null;
                }
                written[phase] = destination.Binding.MotionChannels(destination, properties, token);
            }
            catch (NotSupportedException error) when (!SceneBoundResourceFailure.IsResourceFailure(error))
            {
                return null;
            }
            catch (ArithmeticException error) when (error is not OverflowException)
            {
                return null;
            }
        }
        var native = SceneSourcePoseTaylor.TryCreate(source, SceneSourcePoseBounds.MaximumWorkItems, charge, token);
        if (native is null)
        {
            return null;
        }
        for (var phase = 0; phase < original.Length; phase++)
        {
            charge(jointCount);
            original[phase] = new S[checked(jointCount * 16)];
            for (var joint = 0; joint < jointCount; joint++)
            {
                var matrix = original[phase].AsSpan(joint * 16, 16);
                native.Skin(skin, joint, phase).CopyTo(matrix);
                SceneMotionRuntimeImages.ContractErrors(matrix, source.SkinMatrices[skin][joint], token);
            }
        }
        return new SceneGranny2SkinMotion(source, skin, original, written, destination.Binding.Output,
            destination.Palette.TargetToArmature.Components, destination.Palette.ArmatureToTarget.Components,
            destination.Binding.MeshWorld.Components, token);
    }

    internal static double Refine(SceneGranny2SkinMotion motion, SceneSourcePoseEnclosure source, int skin,
        BlendNativeSkinWeights weights, int vertex, Vector3 point, double previous, CancellationToken token)
    {
        Span<int> joints = stackalloc int[4];
        Span<byte> bytes = stackalloc byte[4];
        Span<BlendNativeSkinGroup> groups = stackalloc BlendNativeSkinGroup[4];
        Span<int> groupJoints = stackalloc int[4];
        Span<float> groupWeights = stackalloc float[4];
        var count = weights.CopyGroups(vertex, groups, token);
        for (var lane = 0; lane < joints.Length; lane++)
        {
            joints[lane] = weights.Source.JointIndices[vertex * 4 + lane];
            bytes[lane] = weights.Source.Granny2FourWeightBytes![vertex * 4 + lane];
        }
        for (var group = 0; group < count; group++)
        {
            groupJoints[group] = groups[group].Joint;
            groupWeights[group] = groups[group].Weight;
        }
        return motion.RefineBlender(source, skin, joints, bytes, groupJoints[..count], groupWeights[..count],
            point, point, previous, token);
    }
}
