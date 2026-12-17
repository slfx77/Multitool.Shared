namespace SharpGLTF.Schema2;

/// <summary>
///     Callback used to preprocess and postprocess json before reading and after writing.
/// </summary>
/// <param name="json">The source json text.</param>
/// <returns>The processed json text.</returns>
public delegate string JsonFilterCallback(string json);
