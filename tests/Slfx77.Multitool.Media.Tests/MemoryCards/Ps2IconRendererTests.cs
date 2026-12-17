using System.Numerics;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.MemoryCards;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.MemoryCards;

/// <summary>Pictures of PlayStation 2 icons, built by the tests.</summary>
public sealed class Ps2IconRendererTests
{
    private const int Size = 64;
    private static readonly Vector3 Red = Vector3.UnitX;
    private static readonly Vector3 Green = Vector3.UnitY;

    /// <summary>The icon covers the middle, and its background blends the four corners at the save's opacity.</summary>
    [Fact]
    public void TheIconLiesOnItsBackground()
    {
        var scene = new Ps2IconScene(0.5f, [Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, Vector3.One], [], [], Vector3.One);
        var picture = new Ps2IconRenderer(Model([Square(0, Red)]), scene).Render(Size, Size, new Ps2IconView(0, 0));

        Assert.Equal([255, 0, 0, 255], At(picture, Size / 2, Size / 2));
        Assert.Equal([255, 0, 0, 128], At(picture, 0, 0));
        Assert.Equal([0, 255, 0, 128], At(picture, Size - 1, 0));
        Assert.Equal([0, 0, 255, 128], At(picture, 0, Size - 1));
        Assert.Equal([255, 255, 255, 128], At(picture, Size - 1, Size - 1));
    }

    /// <summary>Without its background the picture is transparent around the icon.</summary>
    [Fact]
    public void WithoutABackgroundTheCornersAreTransparent()
    {
        var scene = new Ps2IconScene(1, [Vector3.One, Vector3.One, Vector3.One, Vector3.One], [], [], Vector3.One);
        var picture = new Ps2IconRenderer(Model([Square(0, Red)]), scene).Render(Size, Size, new Ps2IconView(0, 0, false));

        Assert.Equal([255, 0, 0, 255], At(picture, Size / 2, Size / 2));
        Assert.Equal([0, 0, 0, 0], At(picture, 0, 0));
    }

    /// <summary>The nearer of two surfaces is seen, whichever the file lists first, and the other one from behind.</summary>
    /// <param name="nearFirst">Whether the nearer surface comes first.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheNearerSurfaceIsSeen(bool nearFirst)
    {
        var (near, far) = (Square(-0.5f, Red), Square(0.5f, Green));
        var renderer = new Ps2IconRenderer(Model([nearFirst ? [.. near, .. far] : [.. far, .. near]]), null);

        Assert.Equal([255, 0, 0, 255], At(renderer.Render(Size, Size, new Ps2IconView(0, 0)), Size / 2, Size / 2));
        Assert.Equal([0, 255, 0, 255], At(renderer.Render(Size, Size, new Ps2IconView(MathF.PI, 0)), Size / 2, Size / 2));
    }

    /// <summary>Each light adds to the sides that face it.</summary>
    [Fact]
    public void LightsReachTheSidesThatFaceThem()
    {
        var scene = new Ps2IconScene(1, new Vector3[4], [new Vector3(0, 0, -3), new Vector3(0, 0, 3)],
            [new Vector3(0.5f), Vector3.One], new Vector3(0.25f));
        var picture = new Ps2IconRenderer(Model([Square(0, Vector3.One)]), scene).Render(Size, Size, new Ps2IconView(0, 0));

        // The icon is seen a little from above, so its front turns away from the light by the tilt.
        var expected = 255 * (0.25f + 0.5f * MathF.Cos(0.35f));
        Assert.InRange(At(picture, Size / 2, Size / 2)[0], expected - 1.5f, expected + 1.5f);
    }

    /// <summary>Halfway between two shapes the icon lies halfway between their positions.</summary>
    [Fact]
    public void TheIconMovesBetweenItsShapes()
    {
        var model = Model([Square(0, Red), [.. Square(0, Red).Select(static corner => corner with { Position = corner.Position * 3 })]],
            new Ps2IconAnimation(20, 1, 0, [Track(0, (0, 1), (10, 0)), Track(1, (0, 0), (10, 1))]));
        var positions = new Vector3[6];
        Ps2IconMotion.Pose(model, 5, positions);

        Assert.True(Ps2IconMotion.Moves(model));
        Assert.Equal(model.Shapes[0].Select(static position => position * 2), positions);
        Ps2IconMotion.Pose(model, 15, positions);
        Assert.Equal(model.Shapes[1], positions);
    }

    /// <summary>An icon whose animation names a shape it does not have stands still.</summary>
    [Fact]
    public void AnIconWithAnUnknownShapeStandsStill()
    {
        var model = Model([Square(0, Red), Square(1, Red)], new Ps2IconAnimation(20, 1, 0, [Track(2, (0, 1))]));
        var positions = new Vector3[6];
        Ps2IconMotion.Pose(model, 5, positions);

        Assert.False(Ps2IconMotion.Moves(model));
        Assert.Equal(model.Shapes[0], positions);
    }

    /// <summary>The animation passes its speed sixty times a second and starts again at its end.</summary>
    [Fact]
    public void TimeRunsInTheAnimationsOwnFrames()
    {
        var animation = new Ps2IconAnimation(80, 0.5f, 10, []);

        Assert.Equal(40, Ps2IconMotion.Advance(animation, 10, TimeSpan.FromSeconds(1)), 3);
        Assert.Equal(20, Ps2IconMotion.Advance(animation, 70, TimeSpan.FromSeconds(1)), 3);
        Assert.Equal(79, Ps2IconMotion.Wrap(animation, -1), 3);
        Assert.Equal(0, Ps2IconMotion.Wrap(animation with { Length = 0 }, 5));
        Assert.Equal(0, Ps2IconMotion.Wrap(animation, double.NaN));
    }

    /// <summary>Values no console would draw don't stop the picture.</summary>
    [Fact]
    public void DamagedValuesAreDrawnWithout()
    {
        var model = Model([Square(0, Red), Square(0, Red)],
            new Ps2IconAnimation(20, float.NaN, 0, [Track(0, (0, float.NaN), (0, float.PositiveInfinity)), Track(1)]));
        var nothing = new Vector3(float.NaN);
        var scene = new Ps2IconScene(1, new Vector3[4], [nothing, new Vector3(0, 0, -1)], [Vector3.One, nothing], nothing);
        var picture = new Ps2IconRenderer(model, scene).Render(Size, Size, new Ps2IconView(0, 5));

        Assert.Equal([0, 0, 0, 255], At(picture, Size / 2, Size / 2));
        Assert.Equal(0, Ps2IconMotion.Advance(model.Animation, 3, TimeSpan.FromSeconds(1)));
    }

    /// <summary>Two pictures in different sizes by one renderer equal those of two renderers.</summary>
    [Fact]
    public void ARendererCanBeUsedAgain()
    {
        var model = Model([[.. Square(-0.5f, Red), .. Square(0.5f, Green)]]);
        var renderer = new Ps2IconRenderer(model, null);
        renderer.Render(Size * 2, Size, new Ps2IconView(1, 0));

        Assert.Equal(new Ps2IconRenderer(model, null).Render(Size, Size, new Ps2IconView(2, 0)).Pixels.ToArray(),
            renderer.Render(Size, Size, new Ps2IconView(2, 0)).Pixels.ToArray());
        Assert.Throws<ArgumentException>(() => renderer.Draw(new byte[3], 1, 1, default));
    }

    private static byte[] At(DecodedImage picture, int x, int y) => picture.Pixels.Slice((y * picture.Width + x) * 4, 4).ToArray();

    private static Ps2IconTrack Track(int shape, params (float Time, float Weight)[] keys) =>
        new(shape, [.. keys.Select(static key => new Ps2IconKeyFrame(key.Time, key.Weight))]);

    // Two triangles that face the viewer.
    private static Corner[] Square(float depth, Vector3 color) =>
    [
        new(new Vector3(-1, -1, depth), color), new(new Vector3(1, -1, depth), color), new(new Vector3(1, 1, depth), color),
        new(new Vector3(-1, -1, depth), color), new(new Vector3(1, 1, depth), color), new(new Vector3(-1, 1, depth), color)
    ];

    // Built as a file and read back, so the tests draw what the reader gives. Its picture is plain white.
    private static Ps2IconModel Model(Corner[][] shapes, Ps2IconAnimation? animation = null)
    {
        using var file = new MemoryStream();
        using var writer = new BinaryWriter(file);
        writer.Write(0x010000);
        writer.Write(shapes.Length);
        writer.Write(7);
        writer.Write(1f);
        writer.Write(shapes[0].Length);
        for (var vertex = 0; vertex < shapes[0].Length; vertex++)
        {
            foreach (var shape in shapes)
            {
                Write(shape[vertex].Position);
            }

            Write(new Vector3(0, 0, -1));
            writer.Write(0);
            var color = shapes[0][vertex].Color * 128;
            writer.Write([(byte)color.X, (byte)color.Y, (byte)color.Z, 0]);
        }

        animation ??= new Ps2IconAnimation(1, 1, 0, []);
        writer.Write(1);
        writer.Write(animation.Length);
        writer.Write(animation.Speed);
        writer.Write(animation.Offset);
        writer.Write(animation.Tracks.Count);
        foreach (var track in animation.Tracks)
        {
            writer.Write(track.Shape);
            writer.Write(track.Keys.Count);
            foreach (var key in track.Keys)
            {
                writer.Write(key.Time);
                writer.Write(key.Weight);
            }
        }

        var picture = new byte[128 * 128 * 2];
        picture.AsSpan().Fill(byte.MaxValue);
        writer.Write(picture);
        return Ps2IconModel.TryRead(file.ToArray()) ?? throw new InvalidOperationException("The test's icon cannot be read.");

        void Write(Vector3 value)
        {
            writer.Write((short)(value.X * 4096));
            writer.Write((short)(value.Y * 4096));
            writer.Write((short)(value.Z * 4096));
            writer.Write((short)0);
        }
    }

    private readonly record struct Corner(Vector3 Position, Vector3 Color);
}
