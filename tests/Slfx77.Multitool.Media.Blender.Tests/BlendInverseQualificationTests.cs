// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Binds a measured inverse schedule only to the exact executable image that stays pinned during a write.</summary>
public sealed class BlendInverseQualificationTests
{
    private static readonly string[] MeasuredHashes =
    [
        "b952b58cafe44050ae016bda94c91de0968b028b1c7082a824d7087985619642",
        "1a74baefdff10661368a2a544a90a8a41273fea268baccbc7e86c02423501abb"
    ];

    /// <summary>The admitted profile adds no premise; a qualified one needs a measured schedule and an exact hash.</summary>
    [Fact]
    public void ProfilesStateTheirExecutablePremise()
    {
        Assert.False(BlendInverseProfile.Admitted.IsQualified);
        Assert.Equal(string.Empty, BlendInverseProfile.Admitted.Scope);
        var sha = new string('a', 64);
        var qualified = BlendInverseProfile.Qualified(BlendInverseReciprocalSchedule.Division, sha);
        Assert.True(qualified.IsQualified);
        Assert.Contains("Division reciprocal schedule", qualified.Scope, StringComparison.Ordinal);
        Assert.Contains(sha, qualified.Scope, StringComparison.Ordinal);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            BlendInverseProfile.Qualified(BlendInverseReciprocalSchedule.Admitted, sha));
        Assert.Throws<ArgumentException>(() =>
            BlendInverseProfile.Qualified(BlendInverseReciprocalSchedule.Division, new string('A', 64)));
        Assert.Throws<ArgumentException>(() =>
            BlendInverseProfile.Qualified(BlendInverseReciprocalSchedule.Division, "abc"));
        Assert.Equal(MeasuredHashes, BlendRuntimeQualification.Measured.Select(entry => entry.Sha256));
        Assert.All(BlendRuntimeQualification.Measured, measured =>
        {
            Assert.Equal(BlendInverseReciprocalSchedule.Division, measured.Schedule);
            Assert.Equal(measured.Sha256,
                BlendInverseProfile.Qualified(measured.Schedule, measured.Sha256).ExecutableSha256);
        });
    }

    /// <summary>Only an exact length and SHA-256 match qualifies, and the held lease refuses overwrite and rename.</summary>
    [Fact]
    public async Task LeaseQualifiesOnlyTheExactHashedExecutableAndPinsIt()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Executable leases qualify Windows images only.");
        var token = TestContext.Current.CancellationToken;
        var directory = Directory.CreateTempSubdirectory("multitool-blender-lease-").FullName;
        try
        {
            var path = Path.Combine(directory, "blender.exe");
            byte[] bytes = [1, 2, 3, 4, 5, 6, 7, 8];
            await File.WriteAllBytesAsync(path, bytes, token);
            var entry = Entry(bytes);

            Assert.Null(await BlendExecutableLease.AcquireAsync(path, [], token));
            Assert.Null(
                await BlendExecutableLease.AcquireAsync(path, [entry with { Length = bytes.Length + 1 }], token));
            Assert.Null(await BlendExecutableLease.AcquireAsync(path, [entry with { Sha256 = new string('0', 64) }],
                token));
            Assert.Null(await BlendExecutableLease.AcquireAsync("blender.exe", [entry], token));
            Assert.Null(await BlendExecutableLease.AcquireAsync(@"\\server\share\blender.exe", [entry], token));
            BlendExecutableLease held;
            using (var lease = await BlendExecutableLease.AcquireAsync(path, [entry], token))
            {
                held = Assert.IsType<BlendExecutableLease>(lease);
                Assert.Equal(BlendInverseReciprocalSchedule.Division, held.Profile.Schedule);
                Assert.Equal(entry.Sha256, held.Profile.ExecutableSha256);
                Assert.Same(entry, held.Runtime);
                Assert.True(held.MatchesExecutablePath(path));
                Assert.False(held.MatchesExecutablePath(path + ".other"));
                Assert.False(held.MatchesExecutablePath("blender.exe"));
                Assert.ThrowsAny<IOException>(() => File.WriteAllBytes(path, [9]));
                Assert.ThrowsAny<IOException>(() => File.Move(path, path + ".moved"));
                using var reader = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                Assert.Equal(bytes.Length, reader.Length);
            }
            Assert.False(held.MatchesExecutablePath(path));

            await File.WriteAllBytesAsync(path, [9, 9, 9, 9, 9, 9, 9, 9], token);
            Assert.Null(await BlendExecutableLease.AcquireAsync(path, [entry], token));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                BlendExecutableLease.AcquireAsync(path, [entry], new CancellationToken(true)));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>
    ///     Two measured images with identical build labels and lengths retain distinct leases; a third image does not
    ///     inherit either.
    /// </summary>
    [Fact]
    public async Task LeaseDistinguishesSameBuildImagesAndRefusesUnmeasuredReplacement()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Executable leases qualify Windows images only.");
        var token = TestContext.Current.CancellationToken;
        var directory = Directory.CreateTempSubdirectory("multitool-blender-images-").FullName;
        try
        {
            var path = Path.Combine(directory, "blender.exe");
            byte[] first = [1, 2, 3, 4, 5, 6, 7, 8];
            byte[] second = [8, 7, 6, 5, 4, 3, 2, 1];
            var firstEntry = Entry(first);
            var secondEntry = Entry(second);
            Assert.Equal(firstEntry.Version, secondEntry.Version);
            Assert.Equal(firstEntry.BuildHash, secondEntry.BuildHash);
            Assert.Equal(firstEntry.Length, secondEntry.Length);
            Assert.NotEqual(firstEntry.Sha256, secondEntry.Sha256);
            BlendRuntimeQualification.Entry[] entries = [firstEntry, secondEntry];
            foreach (var bytes in new[] { first, second })
            {
                await File.WriteAllBytesAsync(path, bytes, token);
                using var lease = await BlendExecutableLease.AcquireAsync(path, entries, token);
                var held = Assert.IsType<BlendExecutableLease>(lease);
                Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), held.Profile.ExecutableSha256);
                Assert.Equal(BlendInverseReciprocalSchedule.Division, held.Profile.Schedule);
                Assert.ThrowsAny<IOException>(() => File.WriteAllBytes(path, [9, 9, 9, 9, 9, 9, 9, 9]));
            }

            await File.WriteAllBytesAsync(path, [8, 7, 6, 5, 4, 3, 2, 0], token);
            Assert.Null(await BlendExecutableLease.AcquireAsync(path, entries, token));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    /// <summary>A redirecting directory link cannot qualify, even when the executable bytes match.</summary>
    [Fact]
    public async Task LeaseRefusesRedirectingPathComponents()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Executable leases qualify Windows images only.");
        var token = TestContext.Current.CancellationToken;
        var parent = Directory.CreateTempSubdirectory("multitool-blender-link-").FullName;
        var target = Path.Combine(parent, "target");
        var targetFile = Path.Combine(target, "blender.exe");
        var link = Path.Combine(parent, "link");
        Exception? operationFailure = null;
        try
        {
            Directory.CreateDirectory(target);
            byte[] bytes = [5, 4, 3, 2, 1];
            await File.WriteAllBytesAsync(targetFile, bytes, token);
            try
            {
                Directory.CreateSymbolicLink(link, target);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                await CreateJunctionAsync(link, target, token);
            }
            Assert.True(new DirectoryInfo(link).Attributes.HasFlag(FileAttributes.ReparsePoint));
            Assert.Equal(target, new DirectoryInfo(link).LinkTarget);

            var entry = Entry(bytes);
            Assert.Null(await BlendExecutableLease.AcquireAsync(Path.Combine(link, "blender.exe"), [entry], token));
            using var lease =
                await BlendExecutableLease.AcquireAsync(Path.Combine(target, "blender.exe"), [entry], token);
            Assert.NotNull(lease);
        }
        catch (Exception error)
        {
            operationFailure = error;
        }
        var cleanupFailure = RetireLinkFixture(parent, link, target, targetFile);
        if (operationFailure is not null && cleanupFailure is not null)
        {
            throw new AggregateException(operationFailure, cleanupFailure);
        }
        if (operationFailure is not null)
        {
            ExceptionDispatchInfo.Capture(operationFailure).Throw();
        }
        if (cleanupFailure is not null)
        {
            throw cleanupFailure;
        }
    }

    /// <summary>Unlinks only the exact link, checks target survival, then retires the ordinary owned fixture.</summary>
    private static IOException? RetireLinkFixture(string parent, string link, string target, string targetFile)
    {
        try
        {
            if (Directory.Exists(link))
            {
                // Recursive removal can attempt volume-mount cleanup for an ordinary junction.
                Directory.Delete(link, false);
                if (!File.Exists(targetFile))
                {
                    throw new InvalidDataException("Unlinking the fixture did not preserve its target file.");
                }
            }
            if (Directory.Exists(target))
            {
                if (new DirectoryInfo(target).Attributes.HasFlag(FileAttributes.ReparsePoint))
                {
                    throw new InvalidDataException("The ordinary owned target became a redirecting directory.");
                }
                File.Delete(targetFile);
                Directory.Delete(target, false);
            }
            Directory.Delete(parent, false);
            return null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return new IOException($"Fixture cleanup stopped without recursive traversal. Queue exact link '{link}' " +
                $"before root '{parent}' if it remains; do not retry its target.", error);
        }
    }

    /// <summary>Creates an ordinary unprivileged Windows junction when symbolic links need an unavailable privilege.</summary>
    private static async Task CreateJunctionAsync(string link, string target, CancellationToken token)
    {
        // Pass paths as literal environment values, never interpolated PowerShell syntax.
        const string command = "$ErrorActionPreference='Stop'; $null=New-Item -ItemType Junction " +
            "-Path $env:MULTITOOL_TEST_LINK_PATH -Target $env:MULTITOOL_TEST_LINK_TARGET";
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,
            "WindowsPowerShell", "v1.0", "powershell.exe"))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        start.Environment["MULTITOOL_TEST_LINK_PATH"] = link;
        start.Environment["MULTITOOL_TEST_LINK_TARGET"] = target;
        foreach (var argument in new[] { "-NoLogo", "-NoProfile", "-NonInteractive", "-EncodedCommand",
                     Convert.ToBase64String(Encoding.Unicode.GetBytes(command)) })
        {
            start.ArgumentList.Add(argument);
        }
        var limits = new MediaProcessOptions(4096, diagnosticName: "Blender lease junction fixture")
        {
            ExecutionLimits = new MediaProcessExecutionLimits(TimeSpan.FromSeconds(20), 512L * 1024 * 1024)
        };
        var result = await MediaProcessRunner.RunAsync(start, limits, token);
        Assert.True(result.ExitCode == 0, result.StandardError);
    }

    /// <summary>Describes a fixture executable as though it had been measured.</summary>
    private static BlendRuntimeQualification.Entry Entry(byte[] bytes)
    {
        return new BlendRuntimeQualification.Entry("5.1.1", "b70da489d7f4", bytes.Length,
            Convert.ToHexStringLower(SHA256.HashData(bytes)), BlendInverseReciprocalSchedule.Division, "test fixture");
    }
}
