// SPDX-License-Identifier: 0BSD

using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Seeds source-ordered camera definitions without narrowing authored double-precision lenses.</summary>
internal static class SceneGltfCameraBuilder
{
    /// <summary>Writes every reusable camera and its scoped metadata, including unreferenced or equal-named definitions.</summary>
    /// <param name="document">The structurally validated source camera table.</param>
    /// <param name="cancellationToken">Cancels between camera definitions.</param>
    /// <returns>A schema camera array retaining absent perspective aspect and far-plane fields.</returns>
    internal static JsonArray Create(ModelDocument document, CancellationToken cancellationToken)
    {
        var cameras = new JsonArray();
        foreach (var camera in document.Cameras)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var item = new JsonObject { ["name"] = camera.Name };
            if (camera.ExtrasJson is { } extras)
            {
                item["extras"] = JsonNode.Parse(extras);
            }

            if (camera.Perspective is { } perspective)
            {
                var lens = new JsonObject
                {
                    ["yfov"] = perspective.VerticalFieldOfViewRadians,
                    ["znear"] = perspective.NearPlane
                };
                if (perspective.FarPlane is { } far)
                {
                    lens["zfar"] = far;
                }

                if (perspective.AspectRatio is { } aspect)
                {
                    lens["aspectRatio"] = aspect;
                }

                if (perspective.ExtrasJson is { } metadata)
                {
                    lens["extras"] = JsonNode.Parse(metadata);
                }

                item["type"] = "perspective";
                item["perspective"] = lens;
            }
            else
            {
                var orthographic = camera.Orthographic!;
                var lens = new JsonObject
                {
                    ["xmag"] = orthographic.XMagnitude,
                    ["ymag"] = orthographic.YMagnitude,
                    ["znear"] = orthographic.NearPlane,
                    ["zfar"] = orthographic.FarPlane
                };
                if (orthographic.ExtrasJson is { } metadata)
                {
                    lens["extras"] = JsonNode.Parse(metadata);
                }

                item["type"] = "orthographic";
                item["orthographic"] = lens;
            }

            cameras.Add(item);
        }

        return cameras;
    }
}
