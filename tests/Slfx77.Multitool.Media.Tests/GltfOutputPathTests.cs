using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks the existing publisher's portable filename policy through its pure planning entry point.</summary>
public sealed class GltfOutputPathTests
{
    /// <summary>Planning keeps the exact leaf spelling and normalizes the root without creating it.</summary>
    [Fact]
    public void PlanningPreservesLeafAndCreatesNoDirectory()
    {
        var root = Path.Combine(Path.GetTempPath(), "multitool-glb-plan-tests", Guid.NewGuid().ToString("N"));
        Assert.False(Directory.Exists(root));

        var output = GltfExporter.PlanOutputPath(Path.Combine(root, "child", ".."), "Model.part-1");

        Assert.Equal(Path.Combine(Path.GetFullPath(root), "Model.part-1.glb"), output);
        Assert.False(Directory.Exists(root));
        Assert.False(File.Exists(output));
    }

    /// <summary>A relative root is captured as an absolute destination without changing the process directory.</summary>
    [Fact]
    public void PlanningCapturesRelativeRoot()
    {
        var relative = Path.Combine("TestOutput", "uncreated-" + Guid.NewGuid().ToString("N"));
        var current = Directory.GetCurrentDirectory();

        Assert.Equal(Path.Combine(current, relative, "mesh.glb"), GltfExporter.PlanOutputPath(relative, "mesh"));
        Assert.Equal(current, Directory.GetCurrentDirectory());
        Assert.False(Directory.Exists(relative));
    }

    /// <summary>Unsafe names are rejected rather than sanitized or allowed to change the selected directory.</summary>
    /// <param name="stem">A traversal, portable alias or invalid filename.</param>
    [Theory]
    [InlineData("../outside")]
    [InlineData("..\\outside")]
    [InlineData("CON")]
    [InlineData("lpt1.part")]
    [InlineData("trailing.")]
    [InlineData("bad?")]
    public void PlanningRejectsInvalidPortableStems(string stem)
    {
        var root = Path.Combine(Path.GetTempPath(), "multitool-glb-plan-tests", Guid.NewGuid().ToString("N"));

        Assert.Throws<ArgumentException>(() => GltfExporter.PlanOutputPath(root, stem));
        Assert.False(Directory.Exists(root));
    }
}
