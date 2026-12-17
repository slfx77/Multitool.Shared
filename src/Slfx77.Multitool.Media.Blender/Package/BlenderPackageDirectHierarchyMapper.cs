// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using static Slfx77.Multitool.Media.Blender.Package.BlenderPackageValues;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Retains the source helper forest without changing any prepared pose action, inverse bind or mesh placement.</summary>
internal static class BlenderPackageDirectHierarchyMapper
{
    /// <summary>Maps every nonjoint node, including mesh carriers, and evaluates only its static original ancestry.</summary>
    /// <remarks>
    ///     A Granny 1 node composes with its parent in the qualified Granny1Pc53 order. The identity split nodes folded
    ///     between Granny 1 joints (<see cref="BlendDirectRigTransparentNodes" />) have no row: they are listed by index
    ///     instead, because the child bone's parenting operand already carries them.
    /// </remarks>
    internal static BlenderPackageDirectHierarchyManifest Map(ModelDocument source, CancellationToken token)
    {
        var joints = source.Skins.SelectMany(static skin => skin.JointNodeIndices).ToHashSet();
        if (!BlendDirectRigSourceHierarchy.TryParents(source, joints, out var parents, out var folded, out _, token))
        {
            throw new NotSupportedException("Direct source objects require an unambiguous static forest outside the joint hierarchy.");
        }
        var worlds = new Matrix4x4[source.Nodes.Count];
        var locals = new Matrix4x4[source.Nodes.Count];
        var pending = new Queue<int>();
        for (var index = 0; index < parents.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            if (!joints.Contains(index) && parents[index] < 0)
            {
                pending.Enqueue(index);
            }
        }
        while (pending.TryDequeue(out var index))
        {
            token.ThrowIfCancellationRequested();
            var node = source.Nodes[index];
            var parent = parents[index] < 0 ? Matrix4x4.Identity : worlds[parents[index]];
            locals[index] = node.Granny2Transform is { } frame
                ? frame.ComposeWorld(Matrix4x4.Identity, token) : node.LocalTransform;
            worlds[index] = node.Granny2Transform is { } native ? native.ComposeWorld(parent, token)
                : node.WorldComposition == SceneWorldComposition.Granny1Pc53
                    ? SceneGrannySrtMath.ComposeWorld(node.LocalTransform, parent)
                    : node.LocalTransform * parent;
            if (!SceneValidation.IsFiniteAffine(locals[index]) || !SceneValidation.IsFiniteAffine(worlds[index]))
            {
                throw new NotSupportedException("A direct source helper has a nonfinite or nonaffine original world transform.");
            }
            foreach (var child in node.Children)
            {
                if (!joints.Contains(child) && !folded[child])
                {
                    pending.Enqueue(child);
                }
            }
        }
        var nodes = new List<BlenderPackageDirectNodeManifest>();
        var foldedNodes = new List<int>();
        for (var index = 0; index < parents.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            if (folded[index])
            {
                foldedNodes.Add(index);
            }
            else if (!joints.Contains(index))
            {
                nodes.Add(new BlenderPackageDirectNodeManifest(index, Array.AsReadOnly(ToArray(locals[index])),
                    Array.AsReadOnly(ToArray(worlds[index]))));
            }
        }
        return new BlenderPackageDirectHierarchyManifest(1, nodes.AsReadOnly())
        {
            Folded = foldedNodes.Count == 0 ? null : foldedNodes.AsReadOnly()
        };
    }
}
