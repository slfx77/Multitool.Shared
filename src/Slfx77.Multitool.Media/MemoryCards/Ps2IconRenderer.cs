using System.Numerics;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.MemoryCards;

/// <summary>Draws the icon of a PlayStation 2 save on the background and under the lights the save asks for.</summary>
/// <remarks>Keeps its buffers between pictures, so playing an icon allocates nothing. Not for use on two threads at once.</remarks>
public sealed class Ps2IconRenderer
{
    // Each pixel is the mean of two by two samples.
    private const int Samples = 2;

    // In radii of the icon: how far away it is seen from, and the part of the picture its radius takes.
    private const float Distance = 5f;
    private const float Reach = 0.4f;
    private const float Nearest = 0.1f;
    private const float Tilt = 0.35f;
    private static readonly Vector3 Untextured = new(0.6f);

    private readonly Vector3 _center;
    private readonly Corner[] _corners;
    private readonly (Vector3 Direction, Vector3 Color)[] _lights;
    private readonly Ps2IconModel _model;
    private readonly Vector3[] _normals;
    private readonly Vector3[] _positions;
    private readonly float _radius;
    private readonly Ps2IconScene? _scene;
    private Vector3[] _colors = [];
    private float[] _nearness = [];
    private int _sampleHeight;
    private int _sampleWidth;

    /// <summary>Prepares an icon to be drawn.</summary>
    /// <param name="model">The icon.</param>
    /// <param name="scene">The background and lights its save asks for, or null for an evenly lit icon without a background.</param>
    public Ps2IconRenderer(Ps2IconModel model, Ps2IconScene? scene)
    {
        ArgumentNullException.ThrowIfNull(model);
        _model = model;
        _scene = scene;
        _positions = new Vector3[model.Normals.Count];
        _corners = new Corner[_positions.Length];
        _normals = [.. model.Normals.Select(Unit)];
        _lights = scene is null
            ? []
            : [.. scene.LightDirections.Zip(scene.LightColors, static (direction, color) => (Unit(direction), Finite(color)))];
        (_center, _radius) = Bounds(model);
    }

    /// <summary>Draws a new picture.</summary>
    /// <param name="width">The picture's width in pixels.</param>
    /// <param name="height">The picture's height in pixels.</param>
    /// <param name="view">How the icon is looked at.</param>
    /// <returns>The picture. It is transparent where neither the icon nor its background covers it.</returns>
    public DecodedImage Render(int width, int height, Ps2IconView view)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        var pixels = new byte[checked(width * height * 4)];
        Draw(pixels, width, height, view);
        return new DecodedImage(width, height, pixels);
    }

    /// <summary>Draws into a picture that already exists.</summary>
    /// <param name="rgba">Receives the pixels with straight alpha: exactly width times height times four bytes.</param>
    /// <param name="width">The picture's width in pixels.</param>
    /// <param name="height">The picture's height in pixels.</param>
    /// <param name="view">How the icon is looked at.</param>
    public void Draw(Span<byte> rgba, int width, int height, Ps2IconView view)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (rgba.Length != checked(width * height * 4))
        {
            throw new ArgumentException("The pixels do not match the picture's size.", nameof(rgba));
        }

        Clear(checked(width * Samples), checked(height * Samples));
        Place(view);
        for (var corner = 0; corner < _corners.Length; corner += 3)
        {
            Fill(_corners[corner], _corners[corner + 1], _corners[corner + 2]);
        }

        Resolve(rgba, width, height, view.ShowsBackground ? _scene : null);
    }

    private void Clear(int width, int height)
    {
        (_sampleWidth, _sampleHeight) = (width, height);
        var count = checked(width * height);
        if (_nearness.Length < count)
        {
            _nearness = new float[count];
            _colors = new Vector3[count];
        }

        _nearness.AsSpan(0, count).Clear();
    }

    // Moves every vertex to its place in the picture and lights it. The lights stay with the viewer while the icon turns.
    private void Place(Ps2IconView view)
    {
        Ps2IconMotion.Pose(_model, view.Time, _positions);
        var (turnSine, turnCosine) = MathF.SinCos(view.Turn);
        var (tiltSine, tiltCosine) = MathF.SinCos(Tilt);
        var scale = Reach * Distance * Math.Min(_sampleWidth, _sampleHeight);
        for (var vertex = 0; vertex < _corners.Length; vertex++)
        {
            var place = Turn((_positions[vertex] - _center) / _radius);
            var nearness = 1 / Math.Max(place.Z + Distance, Nearest);
            _corners[vertex] = new Corner(_sampleWidth / 2f + place.X * scale * nearness,
                _sampleHeight / 2f + place.Y * scale * nearness, nearness, _model.TextureCoordinates[vertex] * nearness,
                Lit(Turn(_normals[vertex]), _model.Colors[vertex]) * nearness);
        }

        return;

        Vector3 Turn(Vector3 value)
        {
            var x = value.X * turnCosine + value.Z * turnSine;
            var z = value.Z * turnCosine - value.X * turnSine;
            return new Vector3(x, value.Y * tiltCosine - z * tiltSine, value.Y * tiltSine + z * tiltCosine);
        }
    }

    private Vector3 Lit(Vector3 normal, Vector3 color)
    {
        if (_scene is null)
        {
            return color;
        }

        var light = Finite(_scene.Ambient);
        foreach (var (direction, shade) in _lights)
        {
            light += shade * Math.Max(0, Vector3.Dot(normal, direction));
        }

        return Vector3.Clamp(light * color, Vector3.Zero, Vector3.One);
    }

    private void Fill(Corner a, Corner b, Corner c)
    {
        var area = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
        if (!(MathF.Abs(area) > 1e-6f))
        {
            return;
        }

        var left = Math.Max(0, (int)MathF.Min(a.X, MathF.Min(b.X, c.X)));
        var right = Math.Min(_sampleWidth - 1, (int)MathF.Max(a.X, MathF.Max(b.X, c.X)));
        var top = Math.Max(0, (int)MathF.Min(a.Y, MathF.Min(b.Y, c.Y)));
        var bottom = Math.Min(_sampleHeight - 1, (int)MathF.Max(a.Y, MathF.Max(b.Y, c.Y)));
        for (var y = top; y <= bottom; y++)
        {
            for (var x = left; x <= right; x++)
            {
                var (px, py) = (x + 0.5f - a.X, y + 0.5f - a.Y);
                var toB = (px * (c.Y - a.Y) - py * (c.X - a.X)) / area;
                var toC = ((b.X - a.X) * py - (b.Y - a.Y) * px) / area;
                var toA = 1 - toB - toC;
                var at = y * _sampleWidth + x;
                var nearness = a.Nearness * toA + b.Nearness * toB + c.Nearness * toC;
                if (!(toA >= 0 && toB >= 0 && toC >= 0 && nearness > _nearness[at]))
                {
                    continue;
                }

                _nearness[at] = nearness;
                _colors[at] = Texel((a.Texture * toA + b.Texture * toB + c.Texture * toC) / nearness) *
                              ((a.Light * toA + b.Light * toB + c.Light * toC) / nearness);
            }
        }
    }

    // The picture repeats past its edges, and the four texels around a place are blended.
    private Vector3 Texel(Vector2 at)
    {
        if (_model.Texture is not { } texture)
        {
            return Untextured;
        }

        var (x, y) = (at.X * texture.Width - 0.5f, at.Y * texture.Height - 0.5f);
        var (left, top) = ((int)MathF.Floor(x), (int)MathF.Floor(y));
        var pixels = texture.Pixels.Span;
        return Vector3.Lerp(
            Vector3.Lerp(Pixel(pixels, texture, left, top), Pixel(pixels, texture, left + 1, top), x - left),
            Vector3.Lerp(Pixel(pixels, texture, left, top + 1), Pixel(pixels, texture, left + 1, top + 1), x - left), y - top);
    }

    private static Vector3 Pixel(ReadOnlySpan<byte> pixels, DecodedImage texture, int x, int y)
    {
        var at = (Wrap(y, texture.Height) * texture.Width + Wrap(x, texture.Width)) * 4;
        return new Vector3(pixels[at], pixels[at + 1], pixels[at + 2]) / byte.MaxValue;
    }

    private static int Wrap(int value, int size) => (value % size + size) % size;

    // Puts the samples of each pixel together, over the four background corners blended evenly across the picture.
    private void Resolve(Span<byte> rgba, int width, int height, Ps2IconScene? background)
    {
        for (var y = 0; y < height; y++)
        {
            var down = height > 1 ? (float)y / (height - 1) : 0;
            for (var x = 0; x < width; x++)
            {
                var sum = Vector3.Zero;
                var covered = 0;
                for (var sample = 0; sample < Samples * Samples; sample++)
                {
                    var at = (y * Samples + sample / Samples) * _sampleWidth + x * Samples + sample % Samples;
                    if (_nearness[at] > 0)
                    {
                        sum += _colors[at];
                        covered++;
                    }
                }

                var share = (float)covered / (Samples * Samples);
                sum /= Samples * Samples;
                if (background is not null && covered < Samples * Samples)
                {
                    var across = width > 1 ? (float)x / (width - 1) : 0;
                    var corners = background.BackgroundCorners;
                    var color = Vector3.Lerp(Vector3.Lerp(corners[0], corners[1], across), Vector3.Lerp(corners[2], corners[3], across), down);
                    sum += color * background.BackgroundOpacity * (1 - share);
                    share += background.BackgroundOpacity * (1 - share);
                }

                Write(rgba.Slice((y * width + x) * 4, 4), share > 0 ? sum / share : Vector3.Zero, share);
            }
        }
    }

    private static void Write(Span<byte> pixel, Vector3 color, float alpha)
    {
        pixel[0] = Byte(color.X);
        pixel[1] = Byte(color.Y);
        pixel[2] = Byte(color.Z);
        pixel[3] = Byte(alpha);
    }

    private static byte Byte(float value) => (byte)(Math.Clamp(value, 0, 1) * byte.MaxValue + 0.5f);

    // The middle of every shape together, so a moving icon stays where it is.
    private static (Vector3 Center, float Radius) Bounds(Ps2IconModel model)
    {
        var low = model.Shapes.SelectMany(static shape => shape).Aggregate(Vector3.Min);
        var high = model.Shapes.SelectMany(static shape => shape).Aggregate(Vector3.Max);
        var center = (low + high) / 2;
        var radius = model.Shapes.Max(shape => shape.Max(position => Vector3.Distance(position, center)));
        return (center, radius > 0 ? radius : 1);
    }

    private static Vector3 Unit(Vector3 value) =>
        value.Length() is var length && length > 0 && float.IsFinite(length) ? value / length : Vector3.Zero;

    private static Vector3 Finite(Vector3 value) =>
        float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z) ? value : Vector3.Zero;

    // A vertex in the picture. The texture place and the light are divided by the distance, so they can be blended straight.
    private readonly record struct Corner(float X, float Y, float Nearness, Vector2 Texture, Vector3 Light);
}
