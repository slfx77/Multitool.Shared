// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ScenePaletteLightFixtures;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Preserves the package 1 program identity through subsequent changes to palette-light rendering.</summary>
public sealed class ScenePaletteLightProgramBaselineTests
{
    // Foundation records the value from db40abd4 in the December 4 baseline build.
    private const string ExpectedProgramDigest = "e2162a5953326dc9e45c99534cdb06456dd3fc114ff7767ae05e227b7926905f";

    /// <summary>Uses the existing DigestIsCanonical fixture, with its original image and row literal.</summary>
    [Fact]
    public void ExistingProgramKeepsItsDigest()
    {
        var (_, _, imageDigest) = Png(2, 2, static (x, y) => x + y);
        var program = ConstantProgram(imageDigest, ScenePaletteLightValue.FromLiteral(3));

        Assert.True(string.Equals(ExpectedProgramDigest, program.Digest, StringComparison.Ordinal),
            $"ExpectedProgramDigest = {ExpectedProgramDigest}{Environment.NewLine}Measured program digest = {program.Digest}");
    }
}
