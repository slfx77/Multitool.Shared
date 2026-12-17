using System.Numerics;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Uses Bethesda's separate perspective sky projection for both perspective and orthographic world views.</summary>
/// <remarks>
///     Authored sky vertices remain unchanged. Sphere normalization, celestial layers and weather
///     are source adapter policies. The background uses a 60-degree vertical field of view when the world
///     lens is orthographic, matching the native viewer's initial perspective field of view.
/// </remarks>
internal static class SceneSkyProjection
{
    /// <summary>Builds a perspective background frame with the current eye, orientation and viewport aspect.</summary>
    /// <param name="camera">The exact world frame acknowledged by the same presentation.</param>
    /// <returns>A finite clip transform retaining authored sky shape and perspective under orthographic navigation.</returns>
    internal static Matrix4x4 Create(CameraFrame camera)
    {
        ArgumentNullException.ThrowIfNull(camera);
        if (camera.Lens.IsAuthored)
        {
            var authored = camera.Lens;
            var aspect = authored.IsPerspective
                ? authored.AuthoredAspectRatio
                : Math.Abs(authored.AuthoredHorizontalHalfExtent!.Value / authored.AuthoredVerticalHalfExtent!.Value);
            var backgroundLens = CameraLens.AuthoredPerspective(authored.AuthoredFieldOfViewRadians ?? Math.PI / 3,
                authored.SourceNear > 0 ? Math.Min(authored.SourceNear, 0.1) : 0.1,
                authored.SourceFar is { } far ? Math.Max(far, 32000) : null, aspect);
            var background = new CameraFrame(camera.Pose, backgroundLens, camera.AspectRatio);
            var projection = background.Projection;
            if (!authored.IsPerspective)
            {
                projection.M11 *= Math.Sign(authored.AuthoredHorizontalHalfExtent!.Value);
                projection.M22 *= Math.Sign(authored.AuthoredVerticalHalfExtent!.Value);
            }

            return background.View * projection;
        }

        var fieldOfView = camera.Lens.IsPerspective ? camera.Lens.VerticalExtent : MathF.PI / 3;
        var lens = CameraLens.Perspective(fieldOfView, Math.Min(camera.Lens.Near, 0.1f),
            Math.Max(camera.Lens.Far, 32000f));
        return new CameraFrame(camera.Pose, lens, camera.AspectRatio).ViewProjection;
    }
}
