namespace Slfx77.Multitool.Core.Models;

/// <summary>Explains how a source image participates in the model without inferring its role from a name.</summary>
public enum SceneImageOrigin
{
    /// <summary>The reader has not established the image's origin.</summary>
    Unknown,

    /// <summary>The source explicitly references this image.</summary>
    SourceReference,

    /// <summary>A verified platform rule resolves a companion that the model does not explicitly name.</summary>
    PlatformCompanion,

    /// <summary>A recorded recipe produces this image from other model images.</summary>
    Derived
}
