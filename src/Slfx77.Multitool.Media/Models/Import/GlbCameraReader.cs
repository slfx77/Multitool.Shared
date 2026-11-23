// SPDX-License-Identifier: 0BSD

using System.Text.Json;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models.Import;

/// <summary>Retains authored projection declarations independently of the interactive viewing camera.</summary>
internal static class GlbCameraReader
{
    /// <summary>Copies the complete camera table in original order without narrowing source lens numbers to floats.</summary>
    /// <param name="context">The bounded, schema-validated source and cancellation owner.</param>
    /// <returns>Owned camera declarations including unused entries, repeated names and scoped source metadata.</returns>
    /// <exception cref="InvalidDataException">A projection is missing, mismatched, nonfinite or exceeds the import budget.</exception>
    /// <exception cref="OperationCanceledException">The source import is canceled.</exception>
    internal static IReadOnlyList<SceneCamera> Read(GlbImportContext context)
    {
        var count = GlbJson.Count(context.Root, "cameras");
        context.Budget.Add(checked(count * 192L));
        var result = new List<SceneCamera>(count);
        foreach (var camera in GlbJson.Array(context.Root, "cameras"))
        {
            context.Check();
            var type = camera.GetProperty("type").GetString();
            var perspective = camera.TryGetProperty("perspective", out var perspectiveJson);
            var orthographic = camera.TryGetProperty("orthographic", out var orthographicJson);
            if (perspective == orthographic || type != (perspective ? "perspective" : "orthographic"))
            {
                throw new InvalidDataException("A camera requires exactly its declared projection type.");
            }

            var index = result.Count;
            var name = GlbJson.Name(camera, "");
            var extras = GlbJson.Metadata(camera, index, context);
            if (perspective)
            {
                var lens = new ScenePerspectiveCamera(Number(perspectiveJson, "yfov"), Number(perspectiveJson, "znear"),
                    OptionalNumber(perspectiveJson, "zfar"), OptionalNumber(perspectiveJson, "aspectRatio"),
                    GlbJson.Metadata(perspectiveJson, index, context));
                result.Add(new SceneCamera(name, lens, extrasJson: extras));
            }
            else
            {
                var lens = new SceneOrthographicCamera(Number(orthographicJson, "xmag"),
                    Number(orthographicJson, "ymag"),
                    Number(orthographicJson, "znear"), Number(orthographicJson, "zfar"),
                    GlbJson.Metadata(orthographicJson, index, context));
                result.Add(new SceneCamera(name, orthographic: lens, extrasJson: extras));
            }
        }

        return result;
    }

    /// <summary>Reads a required finite double without replacing unusual but legal source lens values.</summary>
    /// <param name="owner">The exact source lens object.</param>
    /// <param name="name">The required numeric member.</param>
    /// <returns>The original finite double value.</returns>
    /// <exception cref="InvalidDataException">The field is not a finite representable number.</exception>
    private static double Number(JsonElement owner, string name)
    {
        if (!owner.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Number ||
            !value.TryGetDouble(out var number) || !double.IsFinite(number))
        {
            throw new InvalidDataException($"Camera {name} must be a finite number.");
        }

        return number;
    }

    /// <summary>Preserves absence of viewport-dependent aspect or infinite perspective far plane.</summary>
    /// <param name="owner">The exact source lens object.</param>
    /// <param name="name">The optional numeric member.</param>
    /// <returns>The finite authored value or null when the member is absent.</returns>
    private static double? OptionalNumber(JsonElement owner, string name)
    {
        return owner.TryGetProperty(name, out _) ? Number(owner, name) : null;
    }
}
