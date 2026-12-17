// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Reads admitted original-node images without requiring an enclosure of unrelated nodes.</summary>
internal interface ISceneSourcePoseImages
{
    ModelDocument Document { get; }
    SceneAffineMatrixEnvelope GetWorld(int node);
    SceneGranny2FrameBounds? GetFrame(int node);
    int GetParentIndex(int node);
}
