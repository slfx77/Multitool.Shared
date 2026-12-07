// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Refuses portable Subtractive alpha, which the importer's blend graph cannot draw.</summary>
/// <remarks>
///     The portable graph draws an emission term E plus T times the destination. Subtraction needs E = -Sa·S, a
///     negative emission, which that graph cannot draw. A declared render-state blend takes precedence over the
///     portable mode, as in <see cref="BlendPremultipliedTexels" />: a disabled blend draws opaque, and an affine blend
///     (reverse subtraction included) draws through its own display graph. Only a Subtractive material without either
///     is refused. The importer's <c>_subtractive_limitation</c> refuses the same set with the same text, and
///     <c>_build_material</c> names the material as <see cref="RequireSupported" /> does.
/// </remarks>
internal static class BlendSubtractive
{
    /// <summary>The refusal text, shared word for word with the importer.</summary>
    internal const string Message =
        "Portable Subtractive alpha needs a negative emission term, which the portable blend graph cannot draw.";

    /// <summary>Identifies a Subtractive material that would fall back to the portable blend graph.</summary>
    /// <param name="material">The immutable source material.</param>
    /// <returns>The refusal, or null for another mode or a render-state blend that takes precedence.</returns>
    internal static string? Limitation(SceneMaterial material)
    {
        if (material.AlphaMode != SceneAlphaMode.Subtractive)
        {
            return null;
        }

        if (material.RenderState?.Blend is { } blend &&
            (!blend.Enabled || BlendGraphCompiler.Compile(blend).Class == BlendGraphClass.Affine))
        {
            return null;
        }

        return Message;
    }

    /// <summary>Refuses portable Subtractive materials before staging a native Blender process.</summary>
    /// <param name="document">The structurally admitted document.</param>
    /// <param name="cancellationToken">Cancellation checked before and during the material walk.</param>
    /// <exception cref="NotSupportedException">A Subtractive material has no render-state blend the importer can draw.</exception>
    /// <exception cref="OperationCanceledException">Cancellation was requested.</exception>
    internal static void RequireSupported(ModelDocument document, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        for (var index = 0; index < document.Materials.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Limitation(document.Materials[index]) is { } limitation)
            {
                throw new NotSupportedException(string.Create(CultureInfo.InvariantCulture,
                    $"Material {index}: {limitation}"));
            }
        }
    }
}
