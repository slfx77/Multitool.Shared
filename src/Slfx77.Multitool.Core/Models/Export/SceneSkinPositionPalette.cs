// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Owns completed skin-palette certificates for one common animation phase and coordinate context.</summary>
/// <remarks>
///     Created only by SceneSkinPositionCertificate.Prepare or PrepareStoredPalettes. Joint order is exact; no bind
///     inversion, joint
///     pruning, weight normalization or mesh-world multiplication occurs. Storage is O(joints), capped at 65,536 joints;
///     subsequent point/box requests borrow these arrays and allocate no matrices per influence.
/// </remarks>
public sealed class SceneSkinPositionPalette
{
    private readonly SceneSkinPositionJoint[] _joints;
    private readonly object _motionGate = new();
    private volatile SceneGranny2SkinMotion? _motion;
    private bool _motionImagesSealed;

    /// <summary>Retains completed privately owned entries and their immutable ideal output context.</summary>
    internal SceneSkinPositionPalette(SceneSkinPositionJoint[] joints, SceneHierarchyOutputTransform? output,
        SceneSourcePoseEnclosure? sourcePose = null, int? sourceSkin = null)
    {
        _joints = joints;
        Output = output;
        SourcePose = sourcePose;
        SourceSkin = sourceSkin;
    }

    /// <summary>Exact number of joint slots available to source and destination influence indices.</summary>
    public int JointCount => _joints.Length;

    /// <summary>The validated linear output context, applied after source point storage.</summary>
    internal SceneHierarchyOutputTransform? Output { get; }

    /// <summary>The exact immutable native source owner, retained only by typed source-palette preparation.</summary>
    internal SceneSourcePoseEnclosure? SourcePose { get; }

    /// <summary>The original skin within SourcePose, with unchanged joint ordinals.</summary>
    internal int? SourceSkin { get; }

    /// <summary>Reads one privately retained entry after the request validates its palette index.</summary>
    internal SceneSkinPositionJoint Joint(int index)
    {
        return _joints[index];
    }

    /// <summary>Reads an optional contracted actual source image without changing the original palette evidence.</summary>
    internal SceneAffineMatrixEnvelope? MotionSourceRuntime(int index)
    {
        return _motion?.SourceRuntime(index);
    }

    /// <summary>Reads an optional contracted actual written image, whose output root is already included.</summary>
    internal SceneAffineMatrixEnvelope? MotionDestinationRuntime(int index)
    {
        return _motion?.DestinationRuntime(index);
    }

    /// <summary>Prevents later image changes before an influence cache captures this exact phase.</summary>
    internal void SealMotionImages()
    {
        lock (_motionGate)
        {
            _motionImagesSealed = true;
        }
    }

    /// <summary>Publishes one completed matching motion owner before any influence preparation can observe it.</summary>
    /// <param name="motion">The fully prepared optional source/destination images bound to this exact palette.</param>
    /// <exception cref="ArgumentException">The motion belongs to a different palette.</exception>
    /// <exception cref="InvalidOperationException">A different owner is attached or influence preparation already began.</exception>
    internal void AttachMotion(SceneGranny2SkinMotion motion)
    {
        if (!motion.Matches(this))
        {
            throw new ArgumentException("Runtime motion images belong to another palette.", nameof(motion));
        }

        lock (_motionGate)
        {
            if (ReferenceEquals(_motion, motion))
            {
                return;
            }

            if (_motion is not null || _motionImagesSealed)
            {
                throw new InvalidOperationException(
                    "Runtime motion images must be attached once before influence preparation.");
            }

            _motion = motion;
        }
    }
}
