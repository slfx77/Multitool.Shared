// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Vortice.DXGI;
using Vortice.Mathematics;
using Xunit;
using static Slfx77.Multitool.WinUI.Direct3D12.Tests.SceneShaderGpuHarness;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>
///     Draws the production scene shader on WARP from both raster sides of a cull-off triangle whose normal faces the
///     light: normal policy 3 lights the back face as the front, with and without a normal map whose bitangent is not
///     reversed, while policy 0 keeps today's dark back face.
/// </summary>
[Collection(Direct3D12DeviceTestGroup.Name)]
public sealed class SceneBackFaceLightingGpuTests
{
    private const string WindowsReason = "The back-face lighting regression requires Windows D3D12 and D3DCompiler.";

    private const string Wrapper = FixtureVertex + """

                                                   float4 FixtureSidePS(PixelInput input, bool frontFace : SV_IsFrontFace) : SV_Target
                                                   {
                                                       float coverage, maskCoverage;
                                                       float4 shaded = ShadeSurface(input, frontFace, coverage, maskCoverage);
                                                       return float4(shaded.rgb, frontFace ? 1.0f : 0.0f);
                                                   }

                                                   """;

    private const float Ambient = .25f;

    /// <summary>Reports whether native calls are available; device and shader failures remain test failures.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>
    ///     Columns: front and back with policy 0, back and front with policy 3, first along the normal's light without
    ///     a map, then with a map tilting the normal toward +Y under a light along +Y. Alpha reports the raster side.
    /// </summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void AuthoredPolicyLightsBothRasterSidesAlike()
    {
        var token = TestContext.Current.CancellationToken;
        // The map's normal is (0, 0.6, 0.8) in tangent space: tangent +X, bitangent +Y, normal +Z.
        using var harness = new SceneShaderGpuHarness(Wrapper, string.Empty, 8, 1, Format.R32G32B32A32_Float, 1,
            false, new Dictionary<int, Vector4[]> { [1] = [new Vector4(.5f, .8f, .9f, 1)] }, new Color4(0, 0, 0, 0),
            token);
        // The covering triangle is clockwise on screen: front with clockwise fronts, back with counterclockwise ones.
        var front = harness.Pipeline("FixtureVS", "FixtureSidePS", Replace(), false, token);
        var back = harness.Pipeline("FixtureVS", "FixtureSidePS", Replace(), true, token);
        var mappedLight = Vector3.UnitY;
        (bool Front, float Policy, bool Mapped)[] cases =
        [
            (true, 0, false), (false, 0, false), (false, 3, false), (true, 3, false),
            (true, 0, true), (false, 0, true), (false, 3, true), (true, 3, true)
        ];
        for (var column = 0; column < cases.Length; column++)
        {
            var (isFront, policy, mapped) = cases[column];
            harness.Draw(isFront ? front : back, Constants(policy, mapped, mapped ? mappedLight : Vector3.UnitZ),
                column, 0, 1, 1);
        }

        var (pixels, _) = harness.Read<float>();

        var tilted = Vector3.Normalize(new Vector3(.5f * 2 - 1, .8f * 2 - 1, .9f * 2 - 1));
        var mappedLit = Ambient + Vector3.Dot(tilted, mappedLight);
        float[] expected = [Ambient + 1, Ambient, Ambient + 1, Ambient + 1, mappedLit, Ambient, mappedLit, mappedLit];
        for (var column = 0; column < cases.Length; column++)
        {
            var at = column * 4;
            Assert.Equal(cases[column].Front ? 1 : 0, pixels[at + 3]);
            for (var channel = 0; channel < 3; channel++)
            {
                Assert.InRange(MathF.Abs(pixels[at + channel] - expected[column]), 0, 1e-4f);
            }
        }

        Assert.True(mappedLit > Ambient + .5f);
    }

    /// <summary>A lit white opaque draw with one normal policy, an optional authored-basis normal map and one light.</summary>
    /// <param name="policy">The normal policy lane.</param>
    /// <param name="mapped">Whether the normal map is enabled with the authored basis.</param>
    /// <param name="light">The unit direction toward the light, at intensity one.</param>
    /// <returns>The complete constants.</returns>
    private static SceneShaderConstants Constants(float policy, bool mapped, Vector3 light)
    {
        return new SceneShaderConstants(Matrix4x4.Identity, Vector4.One, new Vector4(light, 1),
            new Vector4(Ambient, Ambient, Ambient, 0), new Vector4(0, .5f, 0, policy),
            new Vector4(mapped ? 1 : 0, 1, 0, 1));
    }
}
