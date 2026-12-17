namespace SharpGLTF.Schema2;

/// <summary>
///     Determines how resources are written.
/// </summary>
public enum ResourceWriteMode
{
    /// <summary>
    ///     Use the most appropiate mode.
    /// </summary>
    Default,

    /// <summary>
    ///     Resources will be stored as external satellite files.
    /// </summary>
    SatelliteFile,

    /// <summary>
    ///     Resources will be embedded into the JSON encoded in Base64.
    /// </summary>
    /// <remarks>
    ///     When writing to GLB this does not have any effect.<br />
    ///     This flag only has effect with images, not with binary blobs.
    /// </remarks>
    EmbeddedAsBase64,

    /// <summary>
    ///     Resources will be stored as internal binary buffers. Valid only for <see cref="Image" />
    /// </summary>
    BufferView
}
