using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks collision classification from exact platform errors without destination-presence guesses.</summary>
public sealed class ModelCommitClassifierTests
{
    /// <summary>The runtime's real no-overwrite collision preserves both files and matches the platform classifier.</summary>
    [Fact]
    public async Task ActualNoOverwriteMovePreservesDestinationAndStagedFile()
    {
        var directory = Directory.CreateTempSubdirectory("multitool-model-commit-").FullName;
        var staged = Path.Combine(directory, "staged.glb");
        var destination = Path.Combine(directory, "destination.glb");
        try
        {
            await File.WriteAllTextAsync(staged, "staged content", TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(destination, "existing destination", TestContext.Current.CancellationToken);

            var error = Assert.Throws<IOException>(() => File.Move(staged, destination, overwrite: false));

            Assert.True(ModelCommitClassifier.IsAppearedDuringCommit(error, overwrite: false));
            Assert.False(ModelCommitClassifier.IsAppearedDuringCommit(error, overwrite: true));
            Assert.Equal("existing destination", await File.ReadAllTextAsync(destination, TestContext.Current.CancellationToken));
            Assert.Equal("staged content", await File.ReadAllTextAsync(staged, TestContext.Current.CancellationToken));
        }
        finally
        {
            File.Delete(staged);
            File.Delete(destination);
            Directory.Delete(directory, recursive: false);
        }
    }

    /// <summary>Only the running platform's exact file-exists codes can justify a no-overwrite skip.</summary>
    /// <param name="code">A Windows or Unix file-exists error code.</param>
    [Theory]
    [InlineData(80)]
    [InlineData(183)]
    [InlineData(17)]
    public void FileExistsCodesArePlatformSpecific(int code)
    {
        var hresult = OperatingSystem.IsWindows() ? unchecked((int)0x80070000) | code : code;
        var error = new IOException("Synthetic file-exists evidence.", hresult);
        var expected = OperatingSystem.IsWindows() ? code is 80 or 183 : code == 17;

        Assert.Equal(expected, ModelCommitClassifier.IsAppearedDuringCommit(error, overwrite: false));
        Assert.False(ModelCommitClassifier.IsAppearedDuringCommit(error, overwrite: true));
    }

    /// <summary>Access, sharing, storage and unspecified IO failures cannot masquerade as a destination collision.</summary>
    /// <param name="code">A noncollision operating-system code.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(13)]
    [InlineData(28)]
    [InlineData(32)]
    [InlineData(112)]
    public void OtherIoFailuresAreNeverSkips(int code)
    {
        var error = new IOException("The destination may exist, but this failure is unrelated.",
            unchecked((int)0x80070000) | code);

        Assert.False(ModelCommitClassifier.IsAppearedDuringCommit(error, overwrite: false));
        Assert.False(ModelCommitClassifier.IsAppearedDuringCommit(error, overwrite: true));
        Assert.False(ModelCommitClassifier.IsAppearedDuringCommit(new IOException("Unspecified IO failure."), overwrite: false));
    }
}
