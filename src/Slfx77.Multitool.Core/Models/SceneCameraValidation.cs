// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Checks authored lens domains without constraining them to an interactive viewer's lens choices.</summary>
internal static class SceneCameraValidation
{
    /// <summary>Requires one finite, structurally valid lens per indexed authored camera.</summary>
    /// <param name="document">The immutable camera domain to inspect, including unplaced cameras.</param>
    /// <param name="cancellationToken">Cancels between camera definitions.</param>
    /// <exception cref="InvalidDataException">A camera has no unique lens or violates a required numeric domain.</exception>
    internal static void Validate(ModelDocument document, CancellationToken cancellationToken)
    {
        foreach (var camera in document.Cameras)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (camera.Perspective is null == camera.Orthographic is null)
            {
                throw new InvalidDataException(
                    "An authored camera requires exactly one perspective or orthographic lens.");
            }

            if (camera.Perspective is { } perspective)
            {
                if (!double.IsFinite(perspective.VerticalFieldOfViewRadians) ||
                    perspective.VerticalFieldOfViewRadians <= 0 ||
                    !double.IsFinite(perspective.NearPlane) || perspective.NearPlane <= 0 ||
                    (perspective.FarPlane is { } far && (!double.IsFinite(far) || far <= perspective.NearPlane)) ||
                    (perspective.AspectRatio is { } aspect && (!double.IsFinite(aspect) || aspect <= 0)))
                {
                    throw new InvalidDataException(
                        "A perspective camera requires finite positive field of view, near plane and declared aspect, with any far plane beyond its near plane.");
                }
            }
            else if (camera.Orthographic is { } orthographic &&
                     (!double.IsFinite(orthographic.XMagnitude) || orthographic.XMagnitude == 0 ||
                      !double.IsFinite(orthographic.YMagnitude) || orthographic.YMagnitude == 0 ||
                      !double.IsFinite(orthographic.NearPlane) || orthographic.NearPlane < 0 ||
                      !double.IsFinite(orthographic.FarPlane) || orthographic.FarPlane <= orthographic.NearPlane))
            {
                throw new InvalidDataException(
                    "An orthographic camera requires finite nonzero magnitudes, a nonnegative near plane and a farther far plane.");
            }
        }
    }
}
