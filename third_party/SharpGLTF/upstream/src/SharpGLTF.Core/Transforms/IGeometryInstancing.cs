using System.Collections.Generic;

namespace SharpGLTF.Transforms;

public interface IGeometryInstancing
{
    int InstancesCount { get; }

    /// <summary>
    ///     Gets the list of instances produced by this transform.
    /// </summary>
    IReadOnlyList<RigidTransform> WorldTransforms { get; }
}
