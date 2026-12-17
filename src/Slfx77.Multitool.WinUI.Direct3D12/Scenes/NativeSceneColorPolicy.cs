// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Vortice.DXGI;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Admits one complete color domain without changing source materials or output alpha semantics.</summary>
internal static class NativeSceneColorPolicy
{
    /// <summary>Rejects unknown contracts before allocating native resources.</summary>
    /// <param name="domain">The immutable source or capture declaration.</param>
    /// <exception cref="ArgumentOutOfRangeException">The domain is not supported.</exception>
    internal static void Validate(NativeSceneColorDomain domain)
    {
        if (domain is not (NativeSceneColorDomain.LinearLightSrgb or NativeSceneColorDomain.DisplaySrgbOpaque))
        {
            throw new ArgumentOutOfRangeException(nameof(domain));
        }
    }

    /// <summary>Returns the exact typed color RTV, PSO and multisample resolve format.</summary>
    /// <param name="domain">The immutable scene declaration.</param>
    /// <returns>The sRGB view for linear arithmetic or the UNORM view for display arithmetic.</returns>
    internal static Format TargetFormat(NativeSceneColorDomain domain)
    {
        Validate(domain);
        return domain == NativeSceneColorDomain.DisplaySrgbOpaque
            ? Format.B8G8R8A8_UNorm
            : Format.B8G8R8A8_UNorm_SRgb;
    }

    /// <summary>Requires an application owner for display arithmetic without invoking its factory.</summary>
    /// <param name="domain">The selected color domain.</param>
    /// <param name="hasDrawRoute">Whether the input retains an explicit application draw-route factory.</param>
    /// <exception cref="NotSupportedException">Display arithmetic has no application program.</exception>
    internal static void ValidateProgram(NativeSceneColorDomain domain, bool hasDrawRoute)
    {
        Validate(domain);
        if (domain == NativeSceneColorDomain.DisplaySrgbOpaque && !hasDrawRoute)
        {
            throw new NotSupportedException("Display-space scenes require a complete application draw route.");
        }
    }

    /// <summary>Rejects transparent and screen-background requests instead of changing their requested appearance.</summary>
    /// <param name="domain">The scene or capture color contract.</param>
    /// <param name="backgroundAlpha">Requested clear alpha.</param>
    /// <param name="hasScreenBackground">Whether a separate stock screen-background pass is requested.</param>
    /// <exception cref="NotSupportedException">The new domain cannot implement the requested background.</exception>
    internal static void ValidateBackground(NativeSceneColorDomain domain, float backgroundAlpha,
        bool hasScreenBackground)
    {
        Validate(domain);
        if (domain == NativeSceneColorDomain.DisplaySrgbOpaque && (backgroundAlpha != 1 || hasScreenBackground))
        {
            throw new NotSupportedException(
                "Display-space scenes require an opaque clear without a screen-background source.");
        }
    }

    /// <summary>Validates opaque capture before source acquisition or cache lookup.</summary>
    /// <param name="request">The exact immutable output request.</param>
    /// <exception cref="ArgumentNullException">The request is absent.</exception>
    /// <exception cref="NotSupportedException">The request would require undefined display-domain alpha conversion.</exception>
    internal static void ValidateCapture(NativeSceneCaptureRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        NativeSceneDrawSchedule.ValidateCapture(request);
        NativeSceneTextureDeclarations.ValidateCapture(request);
        NativeSceneDisplayBlends.ValidateCapture(request);
        _ = NativeSceneDepthPolicy.TargetFormat(request.DepthFormat);
        ValidateBackground(request.ColorDomain, request.BackgroundAlpha,
            request.Appearance.ScreenBackground is not null);
        if (request.ColorDomain == NativeSceneColorDomain.DisplaySrgbOpaque && !request.IgnoreOutputAlpha)
        {
            throw new NotSupportedException(
                "Display-space capture requires explicitly opaque output; transparent artwork is not supported.");
        }
    }

    /// <summary>Prevents a capture recipe or cached identity from describing a different acquired scene contract.</summary>
    /// <param name="source">The acquired scene's immutable declaration.</param>
    /// <param name="requested">The domain included in the capture recipe and cache identity.</param>
    /// <exception cref="ArgumentException">The two declarations differ.</exception>
    internal static void ValidateMatch(NativeSceneColorDomain source, NativeSceneColorDomain requested)
    {
        Validate(source);
        Validate(requested);
        if (source != requested)
        {
            throw new ArgumentException("The capture color domain does not match its acquired scene.",
                nameof(requested));
        }
    }

    /// <summary>Rejects stock color passes that cannot execute their complete meaning in a display-space target.</summary>
    /// <param name="domain">The immutable scene contract.</param>
    /// <param name="pose">The exact selected, structurally validated instance domain.</param>
    /// <param name="cancellationToken">Cancellation during bounded selected-instance traversal.</param>
    /// <exception cref="ArgumentNullException">The pose is absent.</exception>
    /// <exception cref="NotSupportedException">A selected material requires stock transmission or split blending.</exception>
    internal static void ValidateMaterials(NativeSceneColorDomain domain, ScenePoseWorkspace pose,
        CancellationToken cancellationToken)
    {
        ValidateMaterials(domain, pose, null, cancellationToken);
    }

    /// <summary>Admits display blending only through a validated complete static schedule.</summary>
    /// <param name="domain">The immutable target domain.</param>
    /// <param name="pose">The exact selected source domain.</param>
    /// <param name="schedule">Optional complete application scheduling declaration.</param>
    /// <param name="cancellationToken">Cancellation during material traversal.</param>
    /// <exception cref="NotSupportedException">Transmission or unadmitted split blending requires a stock pass.</exception>
    internal static void ValidateMaterials(NativeSceneColorDomain domain, ScenePoseWorkspace pose,
        NativeSceneDrawSchedule? schedule, CancellationToken cancellationToken)
    {
        NativeSceneDrawOrderAdmission.ValidateSchedule(pose, schedule, cancellationToken);
        ArgumentNullException.ThrowIfNull(pose);
        Validate(domain);
        if (domain != NativeSceneColorDomain.DisplaySrgbOpaque)
        {
            return;
        }

        foreach (var instance in pose.Instances)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var primitive = pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
            var material = primitive.MaterialIndex is { } index ? pose.Document.Materials[index] : null;
            if (material?.TransmissionFactor > 0 || (material?.AlphaMode == SceneAlphaMode.Blend && schedule is null))
            {
                throw new NotSupportedException(
                    "Display-space scenes do not support stock transmission or split-blend passes.");
            }
        }
    }

    /// <summary>Requires an application declaration for every selected primitive, including currently invisible ones.</summary>
    /// <param name="domain">The immutable scene contract.</param>
    /// <param name="pose">The exact selected source-instance domain.</param>
    /// <param name="routes">The retained snapshot of the application's declarations.</param>
    /// <exception cref="ArgumentNullException">A required input is absent.</exception>
    /// <exception cref="NotSupportedException">Any selected primitive would fall through to a stock shader.</exception>
    internal static void ValidateCoverage(NativeSceneColorDomain domain, ScenePoseWorkspace pose,
        IReadOnlyList<NativeScenePrimitiveDrawRoute> routes)
    {
        ArgumentNullException.ThrowIfNull(pose);
        ArgumentNullException.ThrowIfNull(routes);
        Validate(domain);
        if (domain != NativeSceneColorDomain.DisplaySrgbOpaque)
        {
            return;
        }

        var covered = new HashSet<(int Mesh, int Primitive)>();
        foreach (var route in routes)
        {
            ArgumentNullException.ThrowIfNull(route);
            covered.Add((route.MeshIndex, route.PrimitiveIndex));
        }

        foreach (var instance in pose.Instances)
        {
            if (!covered.Contains((instance.MeshIndex, instance.PrimitiveIndex)))
            {
                throw new NotSupportedException(
                    "Display-space scenes require application coverage of every selected primitive; mixed stock draws are unsupported.");
            }
        }
    }

    /// <summary>Preserves the existing linear UI color contract while producing values appropriate for the target.</summary>
    /// <param name="linear">Finite unit-interval linear background or selection color.</param>
    /// <param name="domain">The scene's immutable color domain.</param>
    /// <returns>Unchanged linear color for sRGB targets, or encoded color for UNORM display targets.</returns>
    internal static Vector3 TargetColor(Vector3 linear, NativeSceneColorDomain domain)
    {
        Validate(domain);
        return domain == NativeSceneColorDomain.DisplaySrgbOpaque
            ? new Vector3(Encode(linear.X), Encode(linear.Y), Encode(linear.Z))
            : linear;
    }

    /// <summary>Encodes one existing unit-interval linear UI color without applying alpha arithmetic.</summary>
    /// <param name="linear">The linear channel.</param>
    /// <returns>The sRGB display value.</returns>
    private static float Encode(float linear)
    {
        return linear <= 0.0031308f
            ? linear * 12.92f
            : 1.055f * MathF.Pow(linear, 1f / 2.4f) - 0.055f;
    }
}
