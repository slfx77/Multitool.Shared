// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Presentation;

/// <summary>Checks that the portable tile camera is the native tile style's camera before it moved, to the bit.</summary>
public sealed class ThumbnailFramingTests
{
    /// <summary>The radius the native tile style framed with before the rule moved.</summary>
    private const double StyleRadius = 0.01;

    /// <summary>A Bethesda model's axes (front +Y, Z up) and a Y-up source facing +Z.</summary>
    private static readonly (Vector3 Front, Vector3 Up)[] Axes =
        [(Vector3.UnitY, Vector3.UnitZ), (Vector3.UnitZ, Vector3.UnitY)];

    /// <summary>A square tile and a wide one.</summary>
    private static readonly float[] Aspects = [1f, 16f / 9];

    /// <summary>
    ///     Every subject frames each bounds exactly as the native tile style's own expressions did: pose, lens, aspect,
    ///     view and projection, compared as bit patterns. Near miss: a radius or orientation that drifts on the move.
    /// </summary>
    /// <param name="minX">The bounds' minimum x.</param>
    /// <param name="minY">The bounds' minimum y.</param>
    /// <param name="minZ">The bounds' minimum z.</param>
    /// <param name="maxX">The bounds' maximum x.</param>
    /// <param name="maxY">The bounds' maximum y.</param>
    /// <param name="maxZ">The bounds' maximum z.</param>
    /// <remarks>The bounds are those of the Bethesda tile theory that adopts this rule.</remarks>
    [Theory]
    [InlineData(-3f, -1f, 0f, 5f, 2f, 7f)]
    [InlineData(-64f, -64f, -2f, 64f, 64f, 180f)]
    [InlineData(11980f, -12020f, 11990f, 12020f, -11980f, 12010f)]
    [InlineData(0.25f, 0.5f, 0f, 0.75f, 1.5f, 0.125f)]
    [InlineData(-1500f, -20f, -900f, 2500f, 20f, 4000f)]
    public void EachSubjectFramesAsTheNativeStyleDid(float minX, float minY, float minZ, float maxX, float maxY,
        float maxZ)
    {
        var bounds = new Bounds3(new(minX, minY, minZ), new(maxX, maxY, maxZ));
        foreach (var (front, up) in Axes)
        {
            foreach (var aspect in Aspects)
            {
                AssertSameBits(PortraitFraming.Create(bounds, front, up, aspect, StyleRadius, region: null,
                        orientation: PortraitFramingOrientation.ObjectFrontLowerLeft),
                    ThumbnailFraming.FrameObject(bounds, front, up, aspect));
                AssertSameBits(PortraitFraming.Create(bounds, front, up, aspect, StyleRadius, null,
                        PortraitFramingOrientation.CharacterFacingRight),
                    ThumbnailFraming.FrameCharacter(bounds, front, up, aspect));
                AssertSameBits(CameraFraming.Orthographic(bounds, Vector3.One, up, aspect, StyleRadius),
                    ThumbnailFraming.FrameLevel(bounds, up, aspect));
            }
        }
    }

    /// <summary>A Bethesda model tile looks from the northwest and above, the eye its tiles used before the move.</summary>
    [Fact]
    public void ABethesdaObjectIsSeenFromTheNorthwest()
    {
        var bounds = new Bounds3(new(-3, -1, 0), new(5, 2, 7));
        var frame = ThumbnailFraming.FrameObject(bounds, Vector3.UnitY, Vector3.UnitZ, 1);
        var eye = -frame.Pose.Forward;
        var northwest = Vector3.Normalize(new Vector3(-1, 1, 1));
        Assert.True(Vector3.Distance(northwest, eye) < 1e-6f);
        Assert.Equal(0.01, ThumbnailFraming.MinimumRadius);
    }

    private static void AssertSameBits(CameraFrame expected, CameraFrame actual) =>
        Assert.Equal(Bits(expected), Bits(actual));

    private static int[] Bits(CameraFrame frame)
    {
        var values = new List<float>
        {
            frame.AspectRatio, frame.Lens.VerticalExtent, frame.Lens.Near, frame.Lens.Far,
            frame.Lens.IsPerspective ? 1 : 0
        };
        foreach (var vector in new[] { frame.Pose.Position, frame.Pose.Forward, frame.Pose.Right, frame.Pose.Up })
        {
            values.AddRange([vector.X, vector.Y, vector.Z]);
        }
        foreach (var matrix in new[] { frame.View, frame.Projection, frame.ViewProjection })
        {
            for (var row = 0; row < 4; row++)
            {
                for (var column = 0; column < 4; column++)
                {
                    values.Add(matrix[row, column]);
                }
            }
        }
        return values.ConvertAll(BitConverter.SingleToInt32Bits).ToArray();
    }
}
