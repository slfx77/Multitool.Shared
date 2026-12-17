using System.Globalization;

namespace Slfx77.Multitool.Media.Tests.Validation;

/// <summary>What one fake validator prints and how it exits, written as files beside the fake.</summary>
/// <param name="StandardOutput">Text written to stdout, or null for none.</param>
/// <param name="StandardError">Text written to stderr, or null for none.</param>
/// <param name="ExitCode">The exit code.</param>
/// <param name="Sleep">Whether the fake publishes its process identifier and then sleeps for sixty seconds.</param>
/// <param name="CaptureInput">Whether the fake copies the file named by its last argument to received.bin.</param>
internal sealed record GltfValidatorFakeBehavior(
    string? StandardOutput = null,
    string? StandardError = null,
    int ExitCode = 0,
    bool Sleep = false,
    bool CaptureInput = false)
{
    /// <summary>Mimics the real validator's --version: banner and usage on stderr only, exit code 1.</summary>
    /// <param name="version">The version the banner reports.</param>
    /// <returns>The behavior.</returns>
    internal static GltfValidatorFakeBehavior StandardErrorBanner(string version)
    {
        return new GltfValidatorFakeBehavior(
            StandardError: $"glTF 2.0 Validator, version {version}\nSupported extensions:\n\tKHR_materials_unlit\n\n" +
                           "Usage: gltf_validator [<options>] <input>\n",
            ExitCode: 1);
    }

    /// <summary>A banner on stdout with exit code 0, as a differently built validator might print it.</summary>
    /// <param name="version">The version the banner reports.</param>
    /// <returns>The behavior.</returns>
    internal static GltfValidatorFakeBehavior StandardOutputBanner(string version)
    {
        return new GltfValidatorFakeBehavior($"glTF 2.0 Validator, version {version}\n");
    }

    /// <summary>Replaces the behavior files in a fake's directory.</summary>
    /// <param name="directory">The directory holding the fake executable.</param>
    internal void WriteTo(string directory)
    {
        Write(Path.Combine(directory, "stdout.bin"), StandardOutput);
        Write(Path.Combine(directory, "stderr.txt"), StandardError);
        Write(Path.Combine(directory, "exit.txt"), ExitCode.ToString(CultureInfo.InvariantCulture));
        Write(Path.Combine(directory, "sleep.flag"), Sleep ? "sleep" : null);
        Write(Path.Combine(directory, "capture-input.flag"), CaptureInput ? "capture" : null);
    }

    /// <summary>Writes UTF-8 text without a byte order mark, or removes the file for null.</summary>
    /// <param name="path">The behavior file.</param>
    /// <param name="text">Its content, or null to remove it.</param>
    private static void Write(string path, string? text)
    {
        if (text is null)
        {
            File.Delete(path);
        }
        else
        {
            File.WriteAllText(path, text);
        }
    }
}
