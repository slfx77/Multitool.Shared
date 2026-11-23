// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Connects one direct native palette window to the existing position and original-slot normal kernels.</summary>
/// <remarks>The authored-control binding entry points qualify local F-Curve/TRS images; the explicit matrix-input
/// entry remains conditional. Full mesh correspondence, original and emitted storage, save/reopen validation and
/// whole-clip coverage remain separate obligations. A null local clip denotes actual unanimated rest.</remarks>
internal sealed class BlendDirectRigDestinationWindow
{
    private IReadOnlyList<BlendArmatureDestinationPalette>? _rootComponentPalettes;

    internal BlendDirectRigDestinationWindow(BlendDirectRigDestinationBinding binding,
        BlendDirectRigLocalWindow local, BlendArmatureDestinationPalette palette,
        IReadOnlyList<BlendMatrixEnvelope> poses)
    {
        Binding = binding;
        Local = local;
        Palette = palette;
        Poses = poses;
    }

    internal BlendDirectRigDestinationBinding Binding { get; }
    internal BlendDirectRigLocalWindow Local { get; }
    internal BlendArmatureDestinationPalette Palette { get; }
    internal IReadOnlyList<BlendMatrixEnvelope> Poses { get; }

    /// <summary>Reuses one complete root-component partition across the failing vertices of this window.</summary>
    internal IReadOnlyList<BlendArmatureDestinationPalette> RootComponentPalettes(Action<int> charge, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (_rootComponentPalettes is null)
        {
            var palettes = new List<BlendArmatureDestinationPalette>();
            foreach (var partition in BlendDirectRigLocalBounds.PartitionRoot(Local, token))
            {
                charge(Local.Evaluator.JointCount);
                palettes.Add(Binding.Enclose(partition, token).Palette);
            }
            _rootComponentPalettes = palettes.AsReadOnly();
        }
        return _rootComponentPalettes;
    }

    /// <summary>Compares this exact source/document/clip/window with the direct native palette in output units.</summary>
    internal double EnclosePosition(SceneSourcePoseEnclosure source, BlendNativeSkinWeights weights, int vertex,
        Vector3 sourcePosition, Vector3 emittedPosition, Span<B> differences, CancellationToken token)
    {
        RequireSource(source, token);
        var skin = Binding.Candidate.SkinIndex;
        return BlendNativeSkinPositionBounds.Enclose(weights, vertex, sourcePosition, emittedPosition,
            source.SkinMatrices[skin], Palette, Binding.Output.IdealSourceTransform, Binding.MeshWorld,
            differences, out _, token, source, skin);
    }

    /// <summary>Uses the unchanged ordered-slot normal graph on these same native chan_mat images.</summary>
    internal void EncloseNormal(Vector3 originalNormal, ReadOnlySpan<int> joints, ReadOnlySpan<float> weights,
        Span<B> rawDestination, Span<B> normalizedDestination, CancellationToken token)
    {
        BlendSkinNormalDestinationBounds.Enclose(originalNormal, joints, weights, Palette,
            rawDestination, normalizedDestination, token);
    }

    /// <summary>Refuses a different document, clip or inclusive time cover instead of silently pairing unrelated images.</summary>
    private void RequireSource(SceneSourcePoseEnclosure source, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(source);
        token.ThrowIfCancellationRequested();
        if (!ReferenceEquals(source.Document, Binding.Set.Source) || source.AnimationIndex != Local.SourceClip ||
            !source.StartSeconds.Equals(Local.StartSeconds) || !source.StopSeconds.Equals(Local.StopSeconds))
        {
            throw new ArgumentException("Source and direct destination images must own the same document and clip window.", nameof(source));
        }
    }
}
