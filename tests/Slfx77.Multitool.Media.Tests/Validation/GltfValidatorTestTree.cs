using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Slfx77.Multitool.Media.Validation;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Validation;

/// <summary>Owns one isolated directory of fake validators, fake payloads and assets, and reads what fakes recorded.</summary>
internal sealed class GltfValidatorTestTree : IDisposable
{
    /// <summary>The version synthetic pins require, distinct from the real pin so no real validator can satisfy it.</summary>
    internal const string TestVersion = "2.0.0-test.1";

    /// <summary>The runtime identifier synthetic pins use; payload tests only hash, so the host OS does not matter.</summary>
    internal const string TestRuntimeIdentifier = "win-x64";

    /// <summary>The payload executable name synthetic pins use.</summary>
    internal const string TestPayloadExecutable = "gltf_validator.exe";

    /// <summary>Creates a unique directory beneath the test output directory.</summary>
    internal GltfValidatorTestTree()
    {
        Root = Path.Combine(AppContext.BaseDirectory, "TestOutput", "gltf-validator-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
    }

    /// <summary>The tree's fully qualified root directory.</summary>
    internal string Root { get; }

    /// <summary>A per-tree tool-cache directory that is never the real per-user cache.</summary>
    internal string CacheRoot => Path.Combine(Root, "cache");

    /// <summary>The executable name a PATH search looks for on this platform.</summary>
    internal static string SearchPathExecutableName =>
        OperatingSystem.IsWindows() ? "gltf_validator.exe" : "gltf_validator";

    /// <summary>The payload directory a synthetic pin implies beneath <see cref="CacheRoot" />.</summary>
    internal string PayloadDirectory => Path.Combine(CacheRoot, "gltf-validator", TestVersion, TestRuntimeIdentifier);

    /// <summary>Removes the tree, retrying briefly while a just-killed fake releases its files.</summary>
    public void Dispose()
    {
        for (var attempt = 1;; attempt++)
        {
            try
            {
                if (Directory.Exists(Root))
                {
                    Directory.Delete(Root, true);
                }

                return;
            }
            catch (Exception error) when (attempt < 5 && error is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(200);
            }
        }
    }

    /// <summary>Creates a fake validator in its own subdirectory.</summary>
    /// <param name="directoryName">A subdirectory name, unique within the tree.</param>
    /// <param name="behavior">What the fake prints and how it exits.</param>
    /// <param name="fileName">The executable name, defaulting to the PATH search name.</param>
    /// <returns>The fake's fully qualified path.</returns>
    internal async Task<string> CreateFakeAsync(string directoryName, GltfValidatorFakeBehavior behavior,
        string? fileName = null)
    {
        var directory = Path.Combine(Root, directoryName);
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, fileName ?? SearchPathExecutableName);
        await GltfValidatorFakeExecutable.CreateAsync(path);
        behavior.WriteTo(directory);
        return path;
    }

    /// <summary>Writes a payload directory the way the restore tool lays it out, composed independently here.</summary>
    /// <param name="content">The payload executable's bytes.</param>
    /// <returns>The payload executable path.</returns>
    internal string CreatePayload(byte[] content)
    {
        var payload = Path.Combine(CacheRoot, "gltf-validator", TestVersion, TestRuntimeIdentifier);
        Directory.CreateDirectory(payload);
        var executable = Path.Combine(payload, TestPayloadExecutable);
        File.WriteAllBytes(executable, content);
        return executable;
    }

    /// <summary>Builds a synthetic pin whose executable digest matches chosen payload bytes.</summary>
    /// <param name="payloadContent">The bytes a valid payload executable holds.</param>
    /// <returns>A pin for <see cref="TestRuntimeIdentifier" /> requiring <see cref="TestVersion" />.</returns>
    internal static GltfValidatorPin CreatePin(byte[] payloadContent)
    {
        var digest = Convert.ToHexStringLower(SHA256.HashData(payloadContent));
        var json = $$"""
                     {
                       "schemaVersion": 1, "tool": "gltf-validator", "version": "{{TestVersion}}", "tag": "{{TestVersion}}",
                       "commit": "{{new string('a', 40)}}",
                       "platforms": {
                         "{{TestRuntimeIdentifier}}": {
                           "archive": "fake.zip", "url": "https://github.com/example/fake/releases/download/v1/fake.zip",
                           "bytes": 1, "sha256": "{{new string('b', 64)}}",
                           "members": {
                             "{{TestPayloadExecutable}}": { "bytes": {{payloadContent.Length}}, "sha256": "{{digest}}", "executable": true }
                           }
                         }
                       }
                     }
                     """;
        return GltfValidatorPin.Parse(Encoding.UTF8.GetBytes(json));
    }

    /// <summary>Reads the arguments a fake recorded on its last run.</summary>
    /// <param name="fakePath">The fake executable.</param>
    /// <returns>The exact arguments in order.</returns>
    internal static IReadOnlyList<string> ReadArguments(string fakePath)
    {
        var bytes = File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(fakePath)!, "args.bin"));
        var text = Encoding.UTF8.GetString(bytes);
        Assert.EndsWith("\0", text, StringComparison.Ordinal);
        return text[..^1].Split('\0');
    }

    /// <summary>Counts how many times a fake has started.</summary>
    /// <param name="fakePath">The fake executable.</param>
    /// <returns>The number of recorded runs.</returns>
    internal static int RunCount(string fakePath)
    {
        var log = Path.Combine(Path.GetDirectoryName(fakePath)!, "runs.log");
        return File.Exists(log) ? File.ReadAllLines(log).Length : 0;
    }

    /// <summary>Reads the file a capturing fake copied from its last argument.</summary>
    /// <param name="fakePath">The fake executable.</param>
    /// <returns>The copied bytes.</returns>
    internal static byte[] ReadReceivedInput(string fakePath)
    {
        return File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(fakePath)!, "received.bin"));
    }

    /// <summary>Waits, with a cold-start allowance, for a fake to publish its process identifier.</summary>
    /// <param name="fakePath">The fake executable.</param>
    /// <param name="timeout">How long to wait.</param>
    /// <returns>The identifier, or null when none was published in time.</returns>
    internal static async Task<int?> WaitForProcessIdAsync(string fakePath, TimeSpan timeout)
    {
        var path = Path.Combine(Path.GetDirectoryName(fakePath)!, "pid.txt");
        var timer = Stopwatch.StartNew();
        while (!File.Exists(path) && timer.Elapsed < timeout)
        {
            await Task.Delay(25, TestContext.Current.CancellationToken);
        }

        return File.Exists(path) ? int.Parse(File.ReadAllText(path), CultureInfo.InvariantCulture) : null;
    }

    /// <summary>Asserts that a fake's process has ended, allowing the runner's bounded cleanup time.</summary>
    /// <param name="processId">The identifier the fake published.</param>
    internal static void AssertProcessEnded(int processId)
    {
        Process process;
        try
        {
            process = Process.GetProcessById(processId);
        }
        catch (ArgumentException)
        {
            return;
        }

        using (process)
        {
            Assert.True(process.WaitForExit(5000), "The fake validator survived cancellation.");
        }
    }
}
