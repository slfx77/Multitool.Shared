namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>One interior framebuffer location with independently calculated Lambert expectations.</summary>
/// <param name="X">Physical pixel column in the 257-pixel target.</param>
/// <param name="Y">Physical pixel row in the 129-pixel target.</param>
/// <param name="ExpectedGray">sRGB bytes for rest or absolute 0-to-1-to-0 animation samples.</param>
internal sealed record ScenePipelineFlatNormalPixel(int X, int Y, IReadOnlyList<int> ExpectedGray);
