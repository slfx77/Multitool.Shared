// SPDX-License-Identifier: 0BSD

using System.Security.Cryptography;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Binds a measured inverse schedule only to the exact executable image that stays pinned during a write.</summary>
public sealed class BlendInverseQualificationTests
{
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
        Assert.Throws<ArgumentOutOfRangeException>(() => BlendInverseProfile.Qualified(BlendInverseReciprocalSchedule.Admitted, sha));
        Assert.Throws<ArgumentException>(() => BlendInverseProfile.Qualified(BlendInverseReciprocalSchedule.Division, new string('A', 64)));
        Assert.Throws<ArgumentException>(() => BlendInverseProfile.Qualified(BlendInverseReciprocalSchedule.Division, "abc"));
        Assert.Equal(new[]
        {
            "b952b58cafe44050ae016bda94c91de0968b028b1c7082a824d7087985619642",
            "1a74baefdff10661368a2a544a90a8a41273fea268baccbc7e86c02423501abb"
        }, BlendRuntimeQualification.Measured.Select(entry => entry.Sha256));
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
            Assert.Null(await BlendExecutableLease.AcquireAsync(path, [entry with { Length = bytes.Length + 1 }], token));
            Assert.Null(await BlendExecutableLease.AcquireAsync(path, [entry with { Sha256 = new string('0', 64) }], token));
            Assert.Null(await BlendExecutableLease.AcquireAsync("blender.exe", [entry], token));
            Assert.Null(await BlendExecutableLease.AcquireAsync(@"\\server\share\blender.exe", [entry], token));
            using (var lease = await BlendExecutableLease.AcquireAsync(path, [entry], token))
            {
                var held = Assert.IsType<BlendExecutableLease>(lease);
                Assert.Equal(BlendInverseReciprocalSchedule.Division, held.Profile.Schedule);
                Assert.Equal(entry.Sha256, held.Profile.ExecutableSha256);
                Assert.ThrowsAny<IOException>(() => File.WriteAllBytes(path, [9]));
                Assert.ThrowsAny<IOException>(() => File.Move(path, path + ".moved"));
                using var reader = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                Assert.Equal(bytes.Length, reader.Length);
            }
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

    /// <summary>Two measured images with identical build labels and lengths retain distinct leases; a third image does not inherit either.</summary>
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
        try
        {
            var target = Directory.CreateDirectory(Path.Combine(parent, "target")).FullName;
            byte[] bytes = [5, 4, 3, 2, 1];
            await File.WriteAllBytesAsync(Path.Combine(target, "blender.exe"), bytes, token);
            var link = Path.Combine(parent, "link");
            try
            {
                Directory.CreateSymbolicLink(link, target);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Assert.Skip("This host cannot create a directory symbolic link.");
            }
            var entry = Entry(bytes);
            Assert.Null(await BlendExecutableLease.AcquireAsync(Path.Combine(link, "blender.exe"), [entry], token));
            using var lease = await BlendExecutableLease.AcquireAsync(Path.Combine(target, "blender.exe"), [entry], token);
            Assert.NotNull(lease);
        }
        finally
        {
            Directory.Delete(parent, true);
        }
    }

    /// <summary>Describes a fixture executable as though it had been measured.</summary>
    private static BlendRuntimeQualification.Entry Entry(byte[] bytes) => new("5.1.1", "b70da489d7f4", bytes.Length,
        Convert.ToHexStringLower(SHA256.HashData(bytes)), BlendInverseReciprocalSchedule.Division, "test fixture");
}
