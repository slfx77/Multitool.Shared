using SharpGLTF.Memory;

namespace SharpGLTF.Schema2;

/// <summary>
///     Callback to control the image writing behavior.
/// </summary>
/// <param name="context">The current model writing context.</param>
/// <param name="assetName">The default gltf URI used to reference the image.</param>
/// <param name="image">The image to write.</param>
/// <returns>
///     The final glTF URI. If it didn't change, return the value of
///     <para name="assetName" />
///     .
/// </returns>
public delegate string ImageWriterCallback(WriteContext context, string assetName, MemoryImage image);
