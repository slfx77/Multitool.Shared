// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Owns completed skin-palette certificates for one common animation phase and coordinate context.</summary>
/// <remarks>Created only by SceneSkinPositionCertificate.Prepare or PrepareStoredPalettes. Joint order is exact; no bind inversion, joint
/// pruning, weight normalization or mesh-world multiplication occurs. Storage is O(joints), capped at 65,536 joints;
/// subsequent point/box requests borrow these arrays and allocate no matrices per influence.</remarks>
public sealed class SceneSkinPositionPalette
{
    private readonly SceneSkinPositionJoint[] _joints;

    /// <summary>Retains completed privately owned entries and their immutable ideal output context.</summary>
    internal SceneSkinPositionPalette(SceneSkinPositionJoint[] joints, SceneHierarchyOutputTransform? output)
    {
        _joints = joints;
        Output = output;
    }

    /// <summary>Exact number of joint slots available to source and destination influence indices.</summary>
    public int JointCount => _joints.Length;
    /// <summary>The validated linear output context, applied after source point storage.</summary>
    internal SceneHierarchyOutputTransform? Output { get; }
    /// <summary>Reads one privately retained entry after the request validates its palette index.</summary>
    internal SceneSkinPositionJoint Joint(int index) => _joints[index];
}
