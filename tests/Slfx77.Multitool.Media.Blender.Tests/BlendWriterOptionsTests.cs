// SPDX-License-Identifier: 0BSD

using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks option-bag validation, defaults and the execution limits the environment builds from them.</summary>
public sealed class BlendWriterOptionsTests
{
    private const long Gibibyte = 1L << 30;

    /// <summary>Builds an ordinal option bag in which the last supplied value wins for a repeated key.</summary>
    /// <param name="pairs">Ordered option key and value pairs.</param>
    private static Dictionary<string, string> Bag(params (string Key, string Value)[] pairs)
    {
        var bag = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, value) in pairs)
        {
            bag[key] = value;
        }

        return bag;
    }

    /// <summary>An empty bag yields the 4 GiB ceiling and ten-minute deadline.</summary>
    [Fact]
    public void EmptyBagAppliesDefaults()
    {
        var options = BlendWriterOptions.Parse(Bag());
        Assert.Null(options.ExplicitBlenderPath);
        Assert.Equal(4 * Gibibyte, options.JobMemoryLimitBytes);
        Assert.Equal(TimeSpan.FromMinutes(10), options.JobTimeout);
    }

    /// <summary>Defaults are materialized into the validated bag; the caller's own text is kept when present.</summary>
    [Fact]
    public void ValidatedBagMaterializesDefaultsAndKeepsDeclaredText()
    {
        var defaults = BlendWriterOptions.Parse(Bag()).ToValidatedBag(null);
        Assert.Equal("4", defaults["blender-memory"]);
        Assert.Equal("10", defaults["blender-timeout"]);
        Assert.False(defaults.ContainsKey("blender"));

        var declared = BlendWriterOptions.Parse(Bag(("blender-memory", "2.5"), ("blender-timeout", "0.5")))
            .ToValidatedBag(null);
        Assert.Equal("2.5", declared["blender-memory"]);
        Assert.Equal("0.5", declared["blender-timeout"]);
    }

    /// <summary>The located executable is materialized only when no explicit selection was made.</summary>
    [Fact]
    public void ValidatedBagCarriesTheLocatedOrExplicitPath()
    {
        var located = Path.Combine(Path.GetTempPath(), "blender.exe");
        Assert.Equal(Path.GetFullPath(located), BlendWriterOptions.Parse(Bag()).ToValidatedBag(located)["blender"]);
        var explicitPath = Path.Combine(Path.GetTempPath(), "explicit", "blender.exe");
        Assert.Equal(Path.GetFullPath(explicitPath),
            BlendWriterOptions.Parse(Bag(("blender", explicitPath))).ToValidatedBag(located)["blender"]);
    }

    /// <summary>Unknown keys are rejected rather than ignored.</summary>
    [Fact]
    public void UnknownKeyIsRejected()
    {
        Assert.Throws<ArgumentException>(() => BlendWriterOptions.Parse(Bag(("quality", "high"))));
    }

    /// <summary>A relative or blank executable selection can never introduce the working directory.</summary>
    /// <param name="value">A path that is not fully qualified.</param>
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("blender.exe")]
    [InlineData("./blender")]
    public void RelativeBlenderPathIsRejected(string value)
    {
        Assert.Throws<ArgumentException>(() => BlendWriterOptions.Parse(Bag(("blender", value))));
    }

    /// <summary>Memory must be a finite decimal in (0, 1024] GiB parsed with the invariant culture.</summary>
    /// <param name="value">A malformed or out-of-range memory text.</param>
    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1025")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("4,5")]
    [InlineData("four")]
    [InlineData("1e-12")]
    public void InvalidMemoryIsRejected(string value)
    {
        Assert.Throws<ArgumentException>(() => BlendWriterOptions.Parse(Bag(("blender-memory", value))));
    }

    /// <summary>Timeout must be a finite decimal in (0, 1440] minutes.</summary>
    /// <param name="value">A malformed or out-of-range timeout text.</param>
    [Theory]
    [InlineData("0")]
    [InlineData("1441")]
    [InlineData("x")]
    public void InvalidTimeoutIsRejected(string value)
    {
        Assert.Throws<ArgumentException>(() => BlendWriterOptions.Parse(Bag(("blender-timeout", value))));
    }

    /// <summary>The environment's limits require 6 GiB at the defaults and hold the 4 GiB floor at 1 GiB.</summary>
    [Fact]
    public void ExecutionLimitsFollowThePublishedAdmissionFloor()
    {
        var defaults = new BlendWriterEnvironment(BlendWriterOptions.Parse(Bag()), null);
        Assert.Equal(6 * Gibibyte, defaults.ExecutionLimits.RequiredAvailablePhysicalMemoryBytes);
        Assert.Equal(6 * Gibibyte, defaults.RequiredAvailablePhysicalMemoryBytes);
        Assert.Equal(TimeSpan.FromMinutes(10), defaults.ExecutionLimits.Deadline);
        Assert.Equal(4 * Gibibyte, defaults.ExecutionLimits.MaximumMemoryBytes);

        var small = new BlendWriterEnvironment(BlendWriterOptions.Parse(Bag(("blender-memory", "1"))), null);
        Assert.Equal(4 * Gibibyte, small.ExecutionLimits.RequiredAvailablePhysicalMemoryBytes);
        Assert.Equal(Gibibyte, small.JobMemoryLimitBytes);
    }

    /// <summary>An unlocated environment plans but declares that it needs an executable.</summary>
    [Fact]
    public void UnlocatedEnvironmentIsExplicit()
    {
        var environment = BlendTestDocuments.UnlocatedEnvironment();
        Assert.Null(environment.ExecutablePath);
        Assert.Null(environment.ExecutableVersion);
        Assert.Null(environment.ToolSource);
        Assert.False(environment.IsLocated);
        Assert.True(environment.RequiresExecutable);
        Assert.Equal("blend", environment.Format);
    }
}
