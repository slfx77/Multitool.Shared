using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>One privately staged pair whose pose and normal outputs are published together by its sample owner.</summary>
internal sealed class SceneSamplePair
{
    /// <summary>Retains component workspaces whose exact identities were established by the private evaluators.</summary>
    /// <param name="pose">Owned double-buffered position workspace.</param>
    /// <param name="normals">Owned double-buffered normal workspace bound to that exact pose.</param>
    internal SceneSamplePair(ScenePoseWorkspace pose, SceneNormalWorkspace normals)
    {
        Pose = pose;
        Normals = normals;
    }

    /// <summary>Gets this pair's private-evaluator pose workspace.</summary>
    internal ScenePoseWorkspace Pose { get; }

    /// <summary>Gets the normal workspace bound to this pair's exact pose identity.</summary>
    internal SceneNormalWorkspace Normals { get; }

    /// <summary>Gets or sets the global sample revision while this pair is inactive.</summary>
    internal long Revision { get; set; }
}
