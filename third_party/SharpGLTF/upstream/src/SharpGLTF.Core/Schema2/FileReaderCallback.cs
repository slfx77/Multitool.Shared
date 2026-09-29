using System;

namespace SharpGLTF.Schema2;

/// <summary>
///     Callback used for loading associated files of current model.
/// </summary>
/// <param name="assetName">the asset relative path.</param>
/// <returns>The file contents as a <see cref="byte" /> array.</returns>
public delegate ArraySegment<byte> FileReaderCallback(string assetName);
