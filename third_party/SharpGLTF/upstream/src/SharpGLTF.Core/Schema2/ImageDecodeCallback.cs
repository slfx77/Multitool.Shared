namespace SharpGLTF.Schema2;

/// <summary>
///     Callback used to intercept the loading of textures so they can be
///     decoded by the client engine and uploaded to the GPU if neccesary.
/// </summary>
/// <param name="image">The Image containing the texture</param>
/// <returns>
///     True if we want to keep the image memory data inside <see cref="Image" />.<br />
///     Otherwise the memory will be cleared and <see cref="Image" /> will be empty.
/// </returns>
public delegate bool ImageDecodeCallback(Image image);
