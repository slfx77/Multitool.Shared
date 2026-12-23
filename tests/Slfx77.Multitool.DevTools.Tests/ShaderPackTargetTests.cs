// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using Xunit;

namespace Slfx77.Multitool.DevTools.Tests;

/// <summary>Runs the shader pack and Direct3D 12 runtime targets in a small project with prepared files.</summary>
public sealed class ShaderPackTargetTests
{
    /// <summary>A build stages every inventory's and work list's prebuilt pack without the pack tool.</summary>
    [Fact]
    public async Task PrebuiltPacksAreStagedForInventoriesAndWorkLists()
    {
        using var repository = new TemporaryRepository();
        WriteProject(repository, "neutral", "gallery", "app");

        var (code, output) = await BuildAsync(repository);

        Assert.True(code == 0, output);
        var staged = Directory.GetFiles(Path.Combine(repository.Root, "out")).Order(StringComparer.Ordinal)
            .Select(path => $"{Path.GetFileName(path)}={File.ReadAllText(path)}");
        Assert.Equal(["app.shaderpack=app", "gallery.shaderpack=gallery", "neutral.shaderpack=neutral"], staged);
    }

    /// <summary>One missing pack fails the build by name and leaves the output without any.</summary>
    [Fact]
    public async Task AMissingPrebuiltPackFailsTheBuild()
    {
        using var repository = new TemporaryRepository();
        WriteProject(repository, "neutral", "gallery");

        var (code, output) = await BuildAsync(repository);

        Assert.NotEqual(0, code);
        Assert.Contains("MTSP0004", output, StringComparison.Ordinal);
        Assert.Contains("app.shaderpack", output, StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Combine(repository.Root, "out")));
    }

    /// <summary>The runtime gets its own folder; a build adds the debug layer, a publish does not.</summary>
    [Fact]
    public async Task TheDirect3D12RuntimeIsCopiedAndPublished()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "The build copies the runtime on Windows.");
        using var repository = new TemporaryRepository();
        WriteProject(repository);
        const string package = "packages/microsoft.direct3d.d3d12/1.621.0/";
        repository.Write(package + "LICENSE.txt", "licence");
        repository.Write(package + "build/native/bin/x64/D3D12Core.dll", "core");
        repository.Write(package + "build/native/bin/x64/d3d12SDKLayers.dll", "layers");

        var (code, output) = await BuildAsync(repository, "CopyMultitoolDirect3D12Runtime;ListPublished");

        Assert.True(code == 0, output);
        var folder = Path.Combine(repository.Root, "out", "D3D12");
        Assert.Equal(["D3D12Core.dll", "LICENSE.txt", "d3d12SDKLayers.dll"],
            Directory.GetFiles(folder).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Contains("published=D3D12/D3D12Core.dll:true;D3D12/LICENSE.txt:true|", output, StringComparison.Ordinal);

        (code, output) = await BuildAsync(repository, "ListPublished", "-p:RuntimeIdentifier=linux-x64");

        Assert.True(code == 0, output);
        Assert.Contains("published=|", output, StringComparison.Ordinal);
    }

    private static void WriteProject(TemporaryRepository repository, params string[] packs)
    {
        repository.Write("app.proj", $"""
            <Project>
              <PropertyGroup>
                <Here>$(MSBuildThisFileDirectory)</Here>
                <TargetDir>$(Here)out/</TargetDir>
                <MultitoolPrebuiltShaderPackDirectory>$(Here)packs</MultitoolPrebuiltShaderPackDirectory>
                <NuGetPackageRoot>$(Here)packages/</NuGetPackageRoot>
              </PropertyGroup>
              <ItemGroup>
                <ShaderPackInventory Include="gallery" />
                <ShaderPackWorkList Include="obj/app.shaderwork" />
              </ItemGroup>
              <Import Project="{Path.Combine(FindRepository(), "build", "Multitool.ShaderPack.targets")}" />
              <Target Name="ListPublished" DependsOnTargets="_MultitoolPublishDirect3D12Runtime">
                <Message Importance="High"
                         Text="published=@(ResolvedFileToPublish->'%(RelativePath):%(ExcludeFromSingleFile)')|" />
              </Target>
            </Project>
            """);
        foreach (var pack in packs)
        {
            repository.Write($"packs/{pack}.shaderpack", pack);
        }
    }

    private static async Task<(int Code, string Output)> BuildAsync(TemporaryRepository repository,
        string targets = "_MultitoolStagePrebuiltShaderPacks", params string[] properties)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = repository.Root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        foreach (var argument in (string[])
                 ["msbuild", "app.proj", "-nologo", "-nodeReuse:false", "-t:" + targets, .. properties])
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        var error = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        return (process.ExitCode, await output + await error);
    }

    private static string FindRepository()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "Multitool.Shared.slnx")))
            {
                return folder.FullName;
            }
        }

        throw new DirectoryNotFoundException("The tests run outside Shared's checkout.");
    }
}
