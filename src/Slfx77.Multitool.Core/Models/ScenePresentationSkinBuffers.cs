// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Owns budgeted position banks and reusable palettes for skins affected by presented joints.</summary>
internal sealed class ScenePresentationSkinBuffers
{
    private readonly Matrix4x4[][] _palettes;
    private Vector3[][] _positions;
    private Vector3[][] _working;

    /// <summary>Counts both position banks and reference tables before allocating any skin output.</summary>
    /// <param name="document">The validated immutable document.</param>
    /// <param name="selected">The selected scene node mask.</param>
    /// <param name="affected">The exact selected mesh nodes requiring presented joint palettes.</param>
    /// <param name="remainingBytes">Numeric/reference payload remaining after presentation matrices and traversal scratch.</param>
    /// <param name="token">Cancels preflight and individual allocations.</param>
    /// <exception cref="InvalidOperationException">The complete skin payload exceeds the remaining budget.</exception>
    internal ScenePresentationSkinBuffers(ModelDocument document, bool[] selected, bool[] affected,
        long remainingBytes, CancellationToken token)
    {
        var instanceCount = 0;
        var bytes = checked((long)document.Skins.Count * (IntPtr.Size + sizeof(byte)));
        if (bytes > remainingBytes)
        {
            throw new InvalidOperationException("Scene presentation skin storage budget exceeded.");
        }

        var skins = new bool[document.Skins.Count];
        for (var nodeIndex = 0; nodeIndex < document.Nodes.Count; nodeIndex++)
        {
            token.ThrowIfCancellationRequested();
            var node = document.Nodes[nodeIndex];
            if (!selected[nodeIndex] || node.MeshIndex is not { } mesh)
            {
                continue;
            }

            var primitives = document.Meshes[mesh].Primitives;
            instanceCount = checked(instanceCount + primitives.Count);
            bytes = checked(bytes + 2L * IntPtr.Size * primitives.Count);
            if (affected[nodeIndex])
            {
                var skin = node.SkinIndex!.Value;
                if (!skins[skin])
                {
                    skins[skin] = true;
                    bytes = checked(bytes + 64L * document.Skins[skin].JointNodeIndices.Count);
                }

                foreach (var primitive in primitives)
                {
                    token.ThrowIfCancellationRequested();
                    bytes = checked(bytes + 24L * primitive.Vertices.Count);
                }
            }

            if (bytes > remainingBytes)
            {
                throw new InvalidOperationException("Scene presentation skin storage budget exceeded.");
            }
        }

        BufferByteCount = bytes;
        _positions = new Vector3[instanceCount][];
        _working = new Vector3[instanceCount][];
        _palettes = new Matrix4x4[document.Skins.Count][];
        for (var skin = 0; skin < skins.Length; skin++)
        {
            token.ThrowIfCancellationRequested();
            _palettes[skin] = skins[skin] ? new Matrix4x4[document.Skins[skin].JointNodeIndices.Count] : [];
        }

        var instance = 0;
        for (var node = 0; node < document.Nodes.Count; node++)
        {
            token.ThrowIfCancellationRequested();
            if (!selected[node] || document.Nodes[node].MeshIndex is not { } mesh)
            {
                continue;
            }

            foreach (var primitive in document.Meshes[mesh].Primitives)
            {
                token.ThrowIfCancellationRequested();
                _positions[instance] = affected[node] ? new Vector3[primitive.Vertices.Count] : [];
                _working[instance] = affected[node] ? new Vector3[primitive.Vertices.Count] : [];
                instance++;
            }
        }
    }

    /// <summary>Numeric/reference bytes in both position banks, reusable palettes and constructor scratch.</summary>
    internal long BufferByteCount { get; }

    /// <summary>Deforms affected draws into the unpublished bank using every original morph target and influence.</summary>
    /// <param name="pose">The complete unchanged source pose supplying target weights and draw identities.</param>
    /// <param name="worlds">The unpublished complete presented joint matrices.</param>
    /// <param name="token">Cancels palette formation and vertex/influence work.</param>
    /// <exception cref="ArithmeticException">A palette or resulting position is not finite.</exception>
    internal void Update(ScenePoseWorkspace pose, ReadOnlySpan<Matrix4x4> worlds, CancellationToken token)
    {
        for (var skinIndex = 0; skinIndex < _palettes.Length; skinIndex++)
        {
            token.ThrowIfCancellationRequested();
            var skin = pose.Document.Skins[skinIndex];
            var palette = _palettes[skinIndex];
            for (var joint = 0; joint < palette.Length; joint++)
            {
                token.ThrowIfCancellationRequested();
                var matrix = skin.InverseBindMatrices[joint] * worlds[skin.JointNodeIndices[joint]];
                if (!SceneAffineTransform.IsFiniteAffine(matrix))
                {
                    throw new ArithmeticException("A presented skin matrix is not finite affine.");
                }

                palette[joint] = matrix;
            }
        }

        for (var instanceIndex = 0; instanceIndex < _working.Length; instanceIndex++)
        {
            token.ThrowIfCancellationRequested();
            var output = _working[instanceIndex];
            if (output.Length == 0)
            {
                continue;
            }

            var instance = pose.Instances[instanceIndex];
            var primitive = pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
            var weights = pose.GetMorphWeights(instance.NodeIndex).Span;
            var palette = _palettes[instance.SkinIndex!.Value];
            for (var vertex = 0; vertex < output.Length; vertex++)
            {
                if ((vertex & 255) == 0)
                {
                    token.ThrowIfCancellationRequested();
                }

                var local = ScenePositionDeformation.Morph(primitive, vertex, weights, token);
                var position = ScenePositionDeformation.Skin(local, primitive.SkinInfluences!, vertex, palette, token);
                if (!SceneValidation.IsFinite(position))
                {
                    throw new ArithmeticException("Presented skin deformation produced a non-finite position.");
                }

                output[vertex] = position;
            }
        }
    }

    /// <summary>Swaps complete banks as part of the enclosing presentation's nonthrowing publication.</summary>
    internal void Publish()
    {
        (_positions, _working) = (_working, _positions);
    }

    /// <summary>Returns presented affected positions or borrows ordinary pose positions without applying a mesh correction.</summary>
    /// <param name="pose">The enclosing presentation's current borrowed pose.</param>
    /// <param name="instanceIndex">The exact selected pose-instance index.</param>
    /// <returns>Borrowed world positions.</returns>
    internal ReadOnlyMemory<Vector3> GetWorldPositions(ScenePoseWorkspace pose, int instanceIndex)
    {
        if ((uint)instanceIndex >= (uint)_positions.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(instanceIndex));
        }

        return _positions[instanceIndex].Length == 0
            ? pose.GetWorldPositions(instanceIndex)
            : _positions[instanceIndex];
    }
}
