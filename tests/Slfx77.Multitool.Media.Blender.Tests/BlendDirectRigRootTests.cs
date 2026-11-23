// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks the exact static root shared by direct preparation, package transport and destination bounds.</summary>
public sealed class BlendDirectRigRootTests
{
    /// <summary>A finite measured root narrows the existing allowance and retains every transported Float32 bit.</summary>
    [Fact]
    public void MeasuredRootBitsReachPackageAndDestinationContext()
    {
        var token = TestContext.Current.CancellationToken;
        var original = BlendDirectRigDestinationFixture.Prepare(optionScale: 2);
        var measured = Matrix4x4.CreateScale(2);
        measured.M11 = MathF.BitIncrement(2);
        measured.M12 = BitConverter.Int32BitsToSingle(int.MinValue);
        var rest = original.Rests[0] with { EvaluatedRoot = measured };
        var set = Assert.IsType<BlendDirectRigSet>(BlendDirectRigSet.TryCreate(original.Source, 2, [rest], token));
        var binding = new BlendDirectRigDestinationBinding(set, 0, token);
        var broad = BlendRootPrecision.Context(set.Source, set.OptionScale);
        Assert.True(broad.ActualDestinationRoot.Components[0].Low < broad.ActualDestinationRoot.Components[0].High);
        Assert.Equal(2, binding.Output.IdealSourceTransform.Components[0].Low);
        Assert.InRange(binding.Output.MaximumRootComponentErrors[0], double.Epsilon,
            broad.MaximumRootComponentErrors[0]);
        var request = new BlenderPackageRequest(set.Source, BlendTestWriter.Options(scale: 2),
            new ModelFidelityReport([]), [], null, null, directRigs: set);
        var layout = BlenderPackageManifestBuilder.Build(request, token);
        var manifest = Assert.Single(layout.Manifest.DirectRigs!);
        Assert.NotNull(manifest.EvaluatedRoot);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(layout.Manifest, BlenderPackageJsonContext.Default.BlenderPackageManifest);
        using var json = JsonDocument.Parse(bytes);
        var stored = json.RootElement.GetProperty("directRigs")[0].GetProperty("evaluatedRoot");
        Assert.Equal(16, stored.GetArrayLength());
        for (var lane = 0; lane < 16; lane++)
        {
            var value = measured[lane / 4, lane % 4];
            var bits = BitConverter.SingleToInt32Bits(value);
            Assert.Equal(bits, BitConverter.SingleToInt32Bits(manifest.EvaluatedRoot[lane]));
            Assert.Equal(bits, BitConverter.SingleToInt32Bits(stored[lane].GetSingle()));
            var interval = binding.Output.ActualDestinationRoot.Components[lane];
            Assert.Equal(BitConverter.DoubleToInt64Bits(value), BitConverter.DoubleToInt64Bits(interval.Low));
            Assert.Equal(BitConverter.DoubleToInt64Bits(value), BitConverter.DoubleToInt64Bits(interval.High));
        }
    }

    /// <summary>The exact observation must still satisfy the original document and option-scale root allowance.</summary>
    [Fact]
    public void MeasuredRootOutsideDeclaredAllowanceIsRefused()
    {
        var token = TestContext.Current.CancellationToken;
        var original = BlendDirectRigDestinationFixture.Prepare(optionScale: 2);
        var rest = original.Rests[0] with { EvaluatedRoot = Matrix4x4.CreateScale(3) };
        var set = Assert.IsType<BlendDirectRigSet>(BlendDirectRigSet.TryCreate(original.Source, 2, [rest], token));
        Assert.Throws<ArgumentException>(() => new BlendDirectRigDestinationBinding(set, 0, token));
    }
}
