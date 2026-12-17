// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>Checks the tile camera and light each kind of subject gets, without a native device.</summary>
public sealed class NativeSceneThumbnailStyleTests
{
    private static readonly Bounds3 Box = new(new Vector3(-1, 0, -2), new Vector3(1, 3, 2));

    /// <summary>An object is seen from the isometric eye on its front, raised, on the side that puts the front lower left.</summary>
    [Theory]
    [InlineData(0f, 0f, 1f, 0f, 1f, 0f)]
    [InlineData(0f, 1f, 0f, 0f, 0f, 1f)]
    public void ObjectUsesTheIsometricEye(float fx, float fy, float fz, float ux, float uy, float uz)
    {
        var front = new Vector3(fx, fy, fz);
        var up = new Vector3(ux, uy, uz);
        var frame = NativeSceneThumbnailStyle.Frame(NativeSceneThumbnailSubject.Object, Box, front, up, 1);
        var expected = PortraitFraming.Create(Box, front, up, 1, .01, region: null,
            orientation: PortraitFramingOrientation.ObjectFrontLowerLeft);
        Assert.Equal(expected.Pose.Position, frame.Pose.Position);
        Assert.Equal(expected.Pose.Forward, frame.Pose.Forward);
        // Equal parts toward the front and up: the true isometric elevation.
        var eye = -frame.Pose.Forward;
        Assert.Equal(Vector3.Dot(eye, front), Vector3.Dot(eye, up), 5);
        Assert.Equal(1 / MathF.Sqrt(3), Vector3.Dot(eye, up), 5);
    }

    /// <summary>A Z-up source with its front along +Y is seen from above the northwest, as Bethesda model tiles are.</summary>
    [Fact]
    public void ObjectEyeMatchesTheNorthwestEyeOfAZUpSource()
    {
        var frame = NativeSceneThumbnailStyle.Frame(NativeSceneThumbnailSubject.Object, Box, Vector3.UnitY, Vector3.UnitZ, 1);
        var eye = -frame.Pose.Forward;
        var northwest = Vector3.Normalize(new Vector3(-1, 1, 1));
        Assert.Equal(northwest.X, eye.X, 5);
        Assert.Equal(northwest.Y, eye.Y, 5);
        Assert.Equal(northwest.Z, eye.Z, 5);
    }

    /// <summary>A figure keeps the shallow three-quarter view and is lit from in front, above and one side.</summary>
    [Fact]
    public void CharacterIsKeyedFromInFront()
    {
        var frame = NativeSceneThumbnailStyle.Frame(NativeSceneThumbnailSubject.Character, Box, Vector3.UnitZ, Vector3.UnitY, 1);
        var expected = PortraitFraming.Create(Box, Vector3.UnitZ, Vector3.UnitY, 1, .01);
        Assert.Equal(expected.Pose.Forward, frame.Pose.Forward);

        var look = NativeSceneThumbnailStyle.Appearance(NativeSceneThumbnailSubject.Character, Vector3.UnitZ, Vector3.UnitY);
        Assert.True(Vector3.Distance(Vector3.Normalize(new Vector3(-0.45f, 0.45f, 1f)), look.LightDirection) < 1e-6f);
        Assert.Equal(NativeSceneThumbnailStyle.CharacterKeyIntensity, look.LightIntensity);
        Assert.Equal(NativeSceneThumbnailStyle.CharacterFill, look.Ambient);
        Assert.Equal(new Vector3(.15f), look.Background);

        var tuned = NativeSceneThumbnailStyle.Appearance(NativeSceneThumbnailSubject.Character, Vector3.UnitZ, Vector3.UnitY,
            keyIntensity: .46f, fill: new Vector3(.29f));
        Assert.Equal(.46f, tuned.LightIntensity);
        Assert.Equal(new Vector3(.29f), tuned.Ambient);
        Assert.Equal(look.LightDirection, tuned.LightDirection);
        Assert.Equal(look.LightDirection, NativeSceneThumbnailStyle.Appearance(NativeSceneThumbnailSubject.Character,
            new Vector3(0, 0, 4), new Vector3(0, 2, 0)).LightDirection);
    }

    /// <summary>Objects and levels are lit evenly, and a level is seen from above whichever axis is up.</summary>
    [Theory]
    [InlineData(0f, 1f, 0f)]
    [InlineData(0f, 0f, 1f)]
    public void ObjectsAndLevelsAreLitEvenly(float ux, float uy, float uz)
    {
        var up = new Vector3(ux, uy, uz);
        foreach (var subject in new[] { NativeSceneThumbnailSubject.Object, NativeSceneThumbnailSubject.Level })
        {
            var look = NativeSceneThumbnailStyle.Appearance(subject, Vector3.UnitX, up, keyIntensity: .1f, fill: Vector3.Zero);
            Assert.True(Vector3.Distance(up, look.LightDirection) < 1e-6f);
            Assert.Equal(1, look.LightIntensity);
            Assert.Equal(Vector3.One, look.Ambient);
            Assert.Equal(new Vector3(.04f), look.Background);
        }
        var level = NativeSceneThumbnailStyle.Frame(NativeSceneThumbnailSubject.Level, Box, Vector3.UnitX, up, 1);
        Assert.True(Vector3.Dot(-level.Pose.Forward, up) > .5f);
        var authored = NativeSceneThumbnailStyle.Appearance(NativeSceneThumbnailSubject.Level, Vector3.UnitX, up,
            background: new Vector3(.2f, .3f, .4f));
        Assert.Equal(new Vector3(.2f, .3f, .4f), authored.Background);
    }

    /// <summary>The style frames every subject by the portable tile rule, so a caller without this renderer matches it.</summary>
    [Fact]
    public void FrameForwardsToThePortableRule()
    {
        var front = Vector3.UnitY;
        var up = Vector3.UnitZ;
        var pairs = new (CameraFrame Style, CameraFrame Portable)[]
        {
            (NativeSceneThumbnailStyle.Frame(NativeSceneThumbnailSubject.Object, Box, front, up, 1.5f),
                ThumbnailFraming.FrameObject(Box, front, up, 1.5f)),
            (NativeSceneThumbnailStyle.Frame(NativeSceneThumbnailSubject.Character, Box, front, up, 1.5f),
                ThumbnailFraming.FrameCharacter(Box, front, up, 1.5f)),
            (NativeSceneThumbnailStyle.Frame(NativeSceneThumbnailSubject.Level, Box, front, up, 1.5f),
                ThumbnailFraming.FrameLevel(Box, up, 1.5f))
        };
        foreach (var (style, portable) in pairs)
        {
            Assert.Equal(portable.View, style.View);
            Assert.Equal(portable.Projection, style.Projection);
        }
    }

    /// <summary>A figure whose front and up are parallel has no side to light from.</summary>
    [Fact]
    public void ParallelAxesAreRefused()
    {
        Assert.Throws<ArgumentException>(() => NativeSceneThumbnailStyle.CharacterKey(Vector3.UnitY, Vector3.UnitY));
    }
}
