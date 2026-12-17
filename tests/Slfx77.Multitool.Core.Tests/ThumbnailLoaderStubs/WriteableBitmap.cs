namespace Microsoft.UI.Xaml.Media.Imaging;

/// <summary>Preserves only image dimensions and object identity at the portable test's presentation boundary.</summary>
public sealed class WriteableBitmap : ImageSource
{
    /// <summary>Creates the placeholder image object returned by the test bitmap factory.</summary>
    /// <param name="width">Width of the already decoded image.</param>
    /// <param name="height">Height of the already decoded image.</param>
    public WriteableBitmap(int width, int height)
    {
        PixelWidth = width;
        PixelHeight = height;
    }

    /// <summary>Gets the image width passed to the presentation boundary.</summary>
    public int PixelWidth { get; }

    /// <summary>Gets the image height passed to the presentation boundary.</summary>
    public int PixelHeight { get; }
}
