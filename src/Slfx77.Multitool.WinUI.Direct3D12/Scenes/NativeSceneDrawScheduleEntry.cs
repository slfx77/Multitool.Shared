// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>One original transparent placement, its authored placed sphere and stable source submission ordinal.</summary>
public readonly record struct NativeSceneDrawScheduleEntry
{
    /// <summary>Copies exact placement identity and finite sphere facts without deriving bounds from geometry.</summary>
    /// <param name="instanceIndex">Original selected pose-instance ordinal.</param>
    /// <param name="instance">Exact node, mesh, primitive and skin tuple at that ordinal.</param>
    /// <param name="worldSphereCenter">Authored placed center in the same coordinate space as the renderer eye.</param>
    /// <param name="worldSphereRadius">Finite nonnegative placed radius in that space.</param>
    /// <param name="submissionOrdinal">Unique zero-based queue submission ordinal; lower values win equal-distance ties.</param>
    /// <exception cref="ArgumentOutOfRangeException">An ordinal, center component or radius is invalid.</exception>
    public NativeSceneDrawScheduleEntry(int instanceIndex, ScenePoseInstance instance, Vector3 worldSphereCenter,
        float worldSphereRadius, int submissionOrdinal)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(instanceIndex);
        ArgumentOutOfRangeException.ThrowIfNegative(submissionOrdinal);
        if (!float.IsFinite(worldSphereCenter.X) || !float.IsFinite(worldSphereCenter.Y) ||
            !float.IsFinite(worldSphereCenter.Z))
        {
            throw new ArgumentOutOfRangeException(nameof(worldSphereCenter));
        }

        if (!float.IsFinite(worldSphereRadius) || worldSphereRadius < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(worldSphereRadius));
        }

        InstanceIndex = instanceIndex;
        Instance = instance;
        WorldSphereCenter = worldSphereCenter;
        WorldSphereRadius = worldSphereRadius;
        SubmissionOrdinal = submissionOrdinal;
    }

    /// <summary>Gets the unchanged original draw-instance ordinal.</summary>
    public int InstanceIndex { get; }

    /// <summary>Gets the exact original placement tuple.</summary>
    public ScenePoseInstance Instance { get; }

    /// <summary>Gets the authored placed center, not an inferred geometry-bounds center.</summary>
    public Vector3 WorldSphereCenter { get; }

    /// <summary>Gets the authored placed radius, including a valid zero radius.</summary>
    public float WorldSphereRadius { get; }

    /// <summary>Gets the source's stable submission order, including its explicit reverse-split choice.</summary>
    public int SubmissionOrdinal { get; }
}
