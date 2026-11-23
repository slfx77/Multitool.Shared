using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks the actual compiled process assembly and forwarding boundary used by independent writers.</summary>
public sealed class MediaProcessingArchitectureTests
{
    private static readonly Type[] ProcessTypes =
    [
        typeof(MediaProcessInputFile), typeof(MediaProcessOptions), typeof(MediaProcessResult),
        typeof(MediaProcessRunner), typeof(StreamingMediaProcess), typeof(StreamingMediaProcessOptions)
    ];

    /// <summary>Process ownership is defined once in Processing and has no dependency on either model writer or image stack.</summary>
    [Fact]
    public void ProcessAssemblyDoesNotImportMediaOrWriterDependencies()
    {
        var assembly = typeof(MediaProcessRunner).Assembly;
        Assert.Equal("Slfx77.Multitool.Media.Processing", assembly.GetName().Name);
        Assert.All(ProcessTypes, type => Assert.Same(assembly, type.Assembly));
        Assert.DoesNotContain(assembly.GetReferencedAssemblies(), dependency =>
            dependency.Name is "Slfx77.Multitool.Media" or "Slfx77.Multitool.Media.Blender" or "SharpGLTF.Core"
                or "SixLabors.ImageSharp");
    }

    /// <summary>The former defining assembly forwards all six public process types to the single new implementation.</summary>
    [Fact]
    public void MediaForwardsExistingCompiledProcessReferences()
    {
        var media = typeof(SceneGltfBuilder).Assembly;
        var forwarded = media.GetForwardedTypes();
        Assert.All(ProcessTypes, type => Assert.Contains(type, forwarded));
        foreach (var type in ProcessTypes)
        {
            Assert.Same(type, Type.GetType($"{type.FullName}, {media.FullName}", true));
        }
    }
}
