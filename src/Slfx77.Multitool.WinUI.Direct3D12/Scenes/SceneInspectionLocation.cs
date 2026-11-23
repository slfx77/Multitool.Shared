using System.Numerics;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Maps one accepted pointer location to an actual device pixel and its original two-by-two derivative quad.</summary>
internal readonly record struct SceneInspectionLocation
{
    /// <summary>Clamps the inclusive panel boundary to its last pixel without changing physical viewport scale.</summary>
    /// <param name="position">Finite right/down coordinates in the closed unit square.</param>
    /// <param name="width">Positive original physical width, within the native two-dimensional target limit.</param>
    /// <param name="height">Positive original physical height.</param>
    /// <param name="preferredAspectRatio">Optional contained aspect of the acknowledged frame.</param>
    /// <exception cref="ArgumentOutOfRangeException">A coordinate or physical dimension is outside its domain.</exception>
    internal SceneInspectionLocation(Vector2 position, uint width, uint height, double? preferredAspectRatio = null)
    {
        if (width is 0 or > 16384)
        {
            throw new ArgumentOutOfRangeException(nameof(width));
        }

        if (height is 0 or > 16384)
        {
            throw new ArgumentOutOfRangeException(nameof(height));
        }

        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) ||
            position.X < 0 || position.X > 1 || position.Y < 0 || position.Y > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(position));
        }

        var framing = SceneViewportFraming.Resolve(width, height, preferredAspectRatio);
        Framing = framing;
        if (!framing.TryNormalize(position, out _))
        {
            throw new ArgumentOutOfRangeException(nameof(position), "The pointer lies outside the scene content.");
        }

        Width = (uint)framing.Width;
        Height = (uint)framing.Height;
        X = framing.X;
        Y = framing.Y;
        PixelX = Math.Min((int)((double)position.X * width), (int)width - 1);
        PixelY = Math.Min((int)((double)position.Y * height), (int)height - 1);
    }

    /// <summary>The physical content width, retained for raster scale and implicit texture derivatives.</summary>
    internal uint Width { get; }

    /// <summary>The physical content height.</summary>
    internal uint Height { get; }

    /// <summary>The content's physical left edge in the complete target.</summary>
    internal int X { get; }

    /// <summary>The content's physical top edge in the complete target.</summary>
    internal int Y { get; }

    /// <summary>The complete visible-surface framing, also supplied to application inspection passes.</summary>
    internal SceneViewportFraming Framing { get; }

    /// <summary>The clicked device-pixel column.</summary>
    internal int PixelX { get; }

    /// <summary>The clicked device-pixel row.</summary>
    internal int PixelY { get; }

    /// <summary>The even column at the beginning of the original derivative quad.</summary>
    internal int QuadX => PixelX & ~1;

    /// <summary>The even row at the beginning of the original derivative quad.</summary>
    internal int QuadY => PixelY & ~1;

    /// <summary>The exact device-pixel center used to reconstruct raster depth, distinct from a continuous pointer ray.</summary>
    internal Vector2 Center => new((PixelX - X + .5f) / Width, (PixelY - Y + .5f) / Height);
}
