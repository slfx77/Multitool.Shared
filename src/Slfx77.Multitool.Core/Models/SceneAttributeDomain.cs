// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Identifies the primitive elements addressed by each source attribute tuple.</summary>
public enum SceneAttributeDomain
{
    /// <summary>One tuple per vertex in the primitive's position table.</summary>
    Vertex = 0,

    /// <summary>One tuple per source point in the declared point domain, including unused points.</summary>
    Point = 1,

    /// <summary>One tuple per authored face, before any reader-supplied triangulation.</summary>
    Face = 2,

    /// <summary>One tuple per authored face corner in face-list order.</summary>
    FaceCorner = 3
}
