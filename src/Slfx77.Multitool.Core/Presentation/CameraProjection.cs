namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Implemented symmetric native camera projections.</summary>
public enum CameraProjection
{
    /// <summary>Objects become smaller with increasing camera depth.</summary>
    Perspective,

    /// <summary>Projected scale is independent of camera depth.</summary>
    Orthographic
}
