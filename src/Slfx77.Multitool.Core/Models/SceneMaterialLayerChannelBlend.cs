// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>One channel a blend changes, with its exact operator, Multiply scale and optional result clamp.</summary>
/// <remarks>
///     A scalar operator on the Normal channel acts on the tangent X and Y and re-derives Z; a result clamp then
///     clamps X and Y to [0, 1], as Starfield's per-component overlay does. Scale is defined only for Multiply and
///     NormalReoriented has no clamp; both are rejected rather than ignored.
/// </remarks>
public sealed record SceneMaterialLayerChannelBlend
{
    /// <summary>Retains an exact channel operation.</summary>
    /// <param name="channel">The channel changed.</param>
    /// <param name="operation">The exact operator.</param>
    /// <param name="scale">The Multiply scale s; it must be one for every other operator.</param>
    /// <param name="clampResult">Whether the result is clamped to [0, 1].</param>
    /// <exception cref="ArgumentOutOfRangeException">The channel or operator is undefined, or the scale is nonfinite.</exception>
    /// <exception cref="ArgumentException">
    ///     NormalReoriented names another channel or clamps its result, or a scale other
    ///     than one is declared on an operator other than Multiply.
    /// </exception>
    public SceneMaterialLayerChannelBlend(SceneMaterialLayerChannel channel,
        SceneMaterialLayerBlendOperation operation, float scale = 1f, bool clampResult = false)
    {
        if (!Enum.IsDefined(channel))
        {
            throw new ArgumentOutOfRangeException(nameof(channel));
        }

        if (!Enum.IsDefined(operation))
        {
            throw new ArgumentOutOfRangeException(nameof(operation));
        }

        SceneMaterialLayerStackValidation.RequireFinite(scale, nameof(scale));
        if (operation == SceneMaterialLayerBlendOperation.NormalReoriented)
        {
            if (channel != SceneMaterialLayerChannel.Normal)
            {
                throw new ArgumentException("Reoriented normal blending applies only to the Normal channel.",
                    nameof(operation));
            }

            if (clampResult)
            {
                throw new ArgumentException("Reoriented normal blending defines no result clamp.",
                    nameof(clampResult));
            }
        }

        if (operation != SceneMaterialLayerBlendOperation.Multiply &&
            BitConverter.SingleToInt32Bits(scale) != BitConverter.SingleToInt32Bits(1f))
        {
            throw new ArgumentException("A channel scale other than one is defined only for Multiply.",
                nameof(scale));
        }

        Channel = channel;
        Operation = operation;
        Scale = scale;
        ClampResult = clampResult;
    }

    /// <summary>The channel changed.</summary>
    public SceneMaterialLayerChannel Channel { get; }

    /// <summary>The exact operator.</summary>
    public SceneMaterialLayerBlendOperation Operation { get; }

    /// <summary>The Multiply scale; one for every other operator.</summary>
    public float Scale { get; }

    /// <summary>Whether the result is clamped to [0, 1].</summary>
    public bool ClampResult { get; }
}
