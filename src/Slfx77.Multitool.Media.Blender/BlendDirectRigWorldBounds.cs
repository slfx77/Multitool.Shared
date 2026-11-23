// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using A = Slfx77.Multitool.Media.Blender.BlendArmatureDestinationArithmetic;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Observes actual helper and bone world frames over the same accepted windows as direct geometry.</summary>
/// <remarks>Bone errors include the intentional edit-bone rest-axis change. They are matrix observations,
/// not deformation errors or a separate position allowance. Every joint is visited, including unweighted joints.</remarks>
internal sealed class BlendDirectRigWorldBounds
{
    private static readonly BlendMatrixEnvelope Identity = BlendMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
    private readonly BlendDirectRigSet _set;
    private readonly Dictionary<int, BlendMatrixEnvelope> _helpers = [];
    private readonly double[] _maximum;
    private readonly bool[] _seen;

    internal BlendDirectRigWorldBounds(BlendDirectRigSet set, CancellationToken token)
    {
        _set = set;
        _maximum = new double[set.Source.Nodes.Count];
        _seen = new bool[_maximum.Length];
        var rows = BlenderPackageDirectHierarchyMapper.Map(set.Source, token).Nodes.ToDictionary(static row => row.Node);
        var joints = set.Source.Skins.SelectMany(static skin => skin.JointNodeIndices).ToHashSet();
        if (!BlendDirectRigSourceHierarchy.TryParents(set.Source, joints, out var parents, token))
        {
            throw new NotSupportedException("Direct world observations require the original helper forest.");
        }
        var root = BlendMatrixEnvelope.FromMatrix(set.Rests[0].EvaluatedRoot);
        var pending = new Queue<int>();
        foreach (var node in rows.Keys)
        {
            if (parents[node] < 0)
            {
                pending.Enqueue(node);
            }
        }
        while (pending.TryDequeue(out var node))
        {
            token.ThrowIfCancellationRequested();
            var local = new BlendMatrixEnvelope(rows[node].LocalMatrix.Select(static value => B.Exact(value)).ToArray());
            var parent = parents[node] < 0 ? root : _helpers[parents[node]];
            _helpers.Add(node, A.Product(Identity, A.Product(local, parent, token), token));
            foreach (var child in set.Source.Nodes[node].Children)
            {
                if (rows.ContainsKey(child))
                {
                    pending.Enqueue(child);
                }
            }
        }
    }

    /// <summary>Consumes only a complete accepted original window; rejected windows never enlarge the report.</summary>
    internal void Include(SceneSourcePoseEnclosure source, IReadOnlyList<BlendDirectRigDestinationWindow> windows,
        CancellationToken token)
    {
        if (!ReferenceEquals(source.Document, _set.Source) || windows.Count != _set.Rigs.Count)
        {
            throw new ArgumentException("World observations require this exact complete direct source.", nameof(source));
        }
        foreach (var window in windows)
        {
            token.ThrowIfCancellationRequested();
            if (!ReferenceEquals(window.Binding.Set, _set) || window.Local.SourceClip != source.AnimationIndex ||
                window.Local.StartSeconds != source.StartSeconds || window.Local.StopSeconds != source.StopSeconds)
            {
                throw new ArgumentException("World observations must share the complete geometry window.", nameof(windows));
            }
            var nodes = _set.Source.Skins[window.Binding.Candidate.SkinIndex].JointNodeIndices;
            for (var joint = 0; joint < nodes.Count; joint++)
            {
                var actual = A.Product(window.Poses[joint], window.Binding.MeshWorld, token);
                IncludeNode(nodes[joint], source, actual, window.Binding.Output.IdealSourceTransform, token);
            }
        }
        var output = windows[0].Binding.Output.IdealSourceTransform;
        foreach (var (node, actual) in _helpers)
        {
            IncludeNode(node, source, actual, output, token);
        }
    }

    internal IReadOnlyList<double> Complete(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (_seen.Contains(false))
        {
            throw new InvalidOperationException("Direct world observations omitted an original node.");
        }
        return Array.AsReadOnly((double[])_maximum.Clone());
    }

    private void IncludeNode(int node, SceneSourcePoseEnclosure source, BlendMatrixEnvelope actual,
        SceneAffineMatrixEnvelope output, CancellationToken token)
    {
        var original = source.WorldMatrices[node].Components;
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 4; column++)
            {
                token.ThrowIfCancellationRequested();
                var ideal = B.Exact(0);
                for (var lane = 0; lane < 4; lane++)
                {
                    ideal += original[row * 4 + lane] * output.Components[lane * 4 + column];
                }
                var error = (actual.Components[row * 4 + column] - ideal).Magnitude();
                if (!double.IsFinite(error))
                {
                    throw new NotSupportedException("Direct world observations require finite complete matrix bounds.");
                }
                _maximum[node] = Math.Max(_maximum[node], error);
            }
        }
        _seen[node] = true;
    }
}
