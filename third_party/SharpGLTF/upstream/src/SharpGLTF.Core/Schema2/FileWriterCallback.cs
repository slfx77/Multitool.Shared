using System;

namespace SharpGLTF.Schema2;

/// <summary>
///     Callback used for saving associated files of the current model.
/// </summary>
/// <param name="assetName">The asset relative path.</param>
/// <param name="assetData">The file contents as a <see cref="byte" /> array.</param>
public delegate void FileWriterCallback(string assetName, ArraySegment<byte> assetData);
