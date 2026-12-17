using System.Text;
using Slfx77.Multitool.Media.Validation;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Validation;

/// <summary>Checks the embedded pin against the committed file and against independently recorded measurements.</summary>
/// <remarks>
///     The constants below were measured on 2026-09-23 by hashing the release assets; they are written out here
///     rather than read from the pin so that an edited pin fails until these are deliberately updated too.
/// </remarks>
public sealed class GltfValidatorPinTests
{
    private const string PinnedVersion = "2.0.0-dev.3.10";
    private const string PinnedCommit = "bcd52cc4ba5f333b2999a58f67cc05ddf28b4fb1";
    private static readonly string[] ExpectedRuntimeIdentifiers = ["linux-x64", "osx-x64", "win-x64"];

    /// <summary>The build embeds exactly the committed pin under its logical resource name.</summary>
    [Fact]
    public void EmbeddedPinEqualsTheCommittedFile()
    {
        Assert.Equal(File.ReadAllBytes(FindCommittedPin()), KhronosGltfValidator.ReadEmbeddedPin());
        Assert.Contains(KhronosGltfValidator.PinResourceName,
            typeof(KhronosGltfValidator).Assembly.GetManifestResourceNames());
    }

    /// <summary>The pin names the measured release.</summary>
    [Fact]
    public void PinIdentifiesTheMeasuredRelease()
    {
        var pin = KhronosGltfValidator.Pin;
        Assert.Equal("gltf-validator", pin.Tool);
        Assert.Equal(PinnedVersion, pin.Version);
        Assert.Equal(PinnedVersion, pin.Tag);
        Assert.Equal(PinnedCommit, pin.Commit);
        Assert.Equal(ExpectedRuntimeIdentifiers, pin.Platforms.Keys.Order(StringComparer.Ordinal));
    }

    /// <summary>Each platform's archive and executable match the independently recorded sizes and digests.</summary>
    /// <param name="runtimeIdentifier">The platform.</param>
    /// <param name="archive">The asset name.</param>
    /// <param name="archiveBytes">The asset size.</param>
    /// <param name="archiveSha256">The asset digest.</param>
    /// <param name="executable">The executable member.</param>
    /// <param name="executableBytes">Its size.</param>
    /// <param name="executableSha256">Its digest.</param>
    [Theory]
    [InlineData("win-x64", "gltf_validator-2.0.0-dev.3.10-win64.zip", 2320898L,
        "c5068f51205deedc28acc3529ee7e11ee60e853454f673093398eba80142202c",
        "gltf_validator.exe", 5520896L, "4388a152ff90b68c6430ae03862e05e257a9d50a500ed7d0eb1cd420dc75ff96")]
    [InlineData("linux-x64", "gltf_validator-2.0.0-dev.3.10-linux64.tar.xz", 2082740L,
        "168eba887964125abe17ae97899b38d0b3cfd73c266c78424c194929ddcbc522",
        "gltf_validator", 6718376L, "5cba1e097935c9efd929d24a49610824259b030f0ae45672273bfbcbb5b87a62")]
    [InlineData("osx-x64", "gltf_validator-2.0.0-dev.3.10-macos64.tar.xz", 1824740L,
        "bce89ceea00b4d3191a8779018f41744b84a4539b127465d63ba83ad0f243fef",
        "gltf_validator", 5655296L, "4751098c84469231c4e06e2ba0f2fe472f3143a35725c7a168b595d2110d7eef")]
    public void PlatformMatchesTheRecordedMeasurements(string runtimeIdentifier, string archive, long archiveBytes,
        string archiveSha256, string executable, long executableBytes, string executableSha256)
    {
        Assert.True(KhronosGltfValidator.Pin.TryGetPlatform(runtimeIdentifier, out var platform));
        Assert.Equal(runtimeIdentifier, platform.RuntimeIdentifier);
        Assert.Equal(archive, platform.Archive);
        Assert.Equal(archiveBytes, platform.Bytes);
        Assert.Equal(archiveSha256, platform.Sha256);
        Assert.Equal(
            new Uri("https://github.com/KhronosGroup/glTF-Validator/releases/download/2.0.0-dev.3.10/" + archive),
            platform.Url);
        Assert.Equal(executable, platform.Executable.Path);
        Assert.Equal(executableBytes, platform.Executable.Bytes);
        Assert.Equal(executableSha256, platform.Executable.Sha256);
        Assert.Single(platform.Members, member => member.Executable);
    }

    /// <summary>Every platform ships its license and notices beside the executable and the two documents.</summary>
    /// <param name="runtimeIdentifier">The platform.</param>
    [Theory]
    [InlineData("win-x64")]
    [InlineData("linux-x64")]
    [InlineData("osx-x64")]
    public void EveryPlatformListsLicenseAndNotices(string runtimeIdentifier)
    {
        Assert.True(KhronosGltfValidator.Pin.TryGetPlatform(runtimeIdentifier, out var platform));
        var paths = platform.Members.Select(member => member.Path).ToArray();
        Assert.Contains("LICENSE", paths);
        Assert.Contains("NOTICES", paths);
        Assert.Contains("docs/config-example.yaml", paths);
        Assert.Contains("docs/validation.schema.json", paths);
        Assert.Equal(5, paths.Length);
        Assert.All(platform.Members.Where(member => !member.Executable), member => Assert.True(member.Bytes > 0));
    }

    /// <summary>An unknown runtime identifier has no platform.</summary>
    [Fact]
    public void UnknownRuntimeIdentifierHasNoPlatform()
    {
        Assert.False(KhronosGltfValidator.Pin.TryGetPlatform("linux-arm64", out var platform));
        Assert.Null(platform);
    }

    /// <summary>The parser refuses the same unsafe or malformed pins the restore tool refuses.</summary>
    /// <param name="replace">Text in the committed pin to replace once.</param>
    /// <param name="with">The replacement.</param>
    [Theory]
    [InlineData("\"schemaVersion\": 1", "\"schemaVersion\": 2")]
    [InlineData("\"tool\": \"gltf-validator\"", "\"tool\": \"other-tool\"")]
    [InlineData("\"tag\": \"2.0.0-dev.3.10\",", "\"version\": \"2.0.0-dev.3.10\", \"tag\": \"2.0.0-dev.3.10\",")]
    [InlineData("\"version\": \"2.0.0-dev.3.10\"", "\"version\": \"../escape\"")]
    [InlineData("\"commit\": \"bcd52cc4", "\"commit\": \"BCD52CC4")]
    [InlineData("\"osx-x64\": {", "\"osx-arm64\": {")]
    [InlineData("\"bytes\": 2320898,", "\"bytes\": 2320898.0,")]
    [InlineData("\"sha256\": \"c5068f51", "\"sha256\": \"C5068F51")]
    [InlineData("\"url\": \"https://github.com/", "\"url\": \"http://github.com/")]
    [InlineData("\"docs/config-example.yaml\": {\n          \"bytes\": 359",
        "\"../config-example.yaml\": {\n          \"bytes\": 359")]
    [InlineData(
        "\"LICENSE\": {\n          \"bytes\": 11560,\n          \"sha256\": \"3ddf9be5c28fe27dad143a5dc76eea25222ad1dd68934a047064e56ed2fa40c5\",\n          \"executable\": false",
        "\"LICENSE\": {\n          \"bytes\": 11560,\n          \"sha256\": \"3ddf9be5c28fe27dad143a5dc76eea25222ad1dd68934a047064e56ed2fa40c5\",\n          \"executable\": true")]
    [InlineData("\"NOTICES\": {\n          \"bytes\": 22286", "\"docs\": {\n          \"bytes\": 22286")]
    [InlineData("\"tool\": \"gltf-validator\"", "\"tool\": \"gltf-validator\\ud800\"")]
    [InlineData("\"NOTICES\": {\n          \"bytes\": 22286", "\"NOTICES\\udc00\": {\n          \"bytes\": 22286")]
    public void MalformedPinIsRefused(string replace, string with)
    {
        var text = Encoding.UTF8.GetString(File.ReadAllBytes(FindCommittedPin())).ReplaceLineEndings("\n");
        var index = text.IndexOf(replace, StringComparison.Ordinal);
        Assert.True(index >= 0, "The committed pin no longer contains the text this case edits: " + replace);
        var edited = string.Concat(text.AsSpan(0, index), with, text.AsSpan(index + replace.Length));
        Assert.Throws<InvalidDataException>(() => GltfValidatorPin.Parse(Encoding.UTF8.GetBytes(edited)));
    }

    /// <summary>
    ///     A pin that is not UTF-8 is refused even where the stray byte sits in a field nothing reads, while
    ///     the same text encoded as UTF-8 parses.
    /// </summary>
    [Fact]
    public void PinThatIsNotUtf8IsRefused()
    {
        var text = Encoding.UTF8.GetString(File.ReadAllBytes(FindCommittedPin()));
        Assert.True(Ascii.IsValid(text), "The committed pin must be ASCII so Latin-1 differs at the edit.");
        var replace = "\"displayName\": \"Khronos glTF Validator\"";
        Assert.Contains(replace, text, StringComparison.Ordinal);
        var edited = text.Replace(replace, "\"displayName\": \"Khronos glTF Validator \u00E9\"",
            StringComparison.Ordinal);
        Assert.Equal(PinnedVersion, GltfValidatorPin.Parse(Encoding.UTF8.GetBytes(edited)).Version);
        var latin1 = Encoding.Latin1.GetBytes(edited);
        var error = Assert.Throws<InvalidDataException>(() => GltfValidatorPin.Parse(latin1));
        Assert.Contains("not valid UTF-8", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Content after the pin's JSON value is refused.</summary>
    [Fact]
    public void TrailingContentIsRefused()
    {
        var bytes = File.ReadAllBytes(FindCommittedPin());
        Assert.Throws<InvalidDataException>(() => GltfValidatorPin.Parse([.. bytes, .. "{}"u8]));
    }

    /// <summary>Finds tools/vendor/gltf-validator/gltf-validator.json above the test output directory.</summary>
    /// <returns>The committed pin's path.</returns>
    private static string FindCommittedPin()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "tools", "vendor", "gltf-validator",
                "gltf-validator.json");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        Assert.Fail("tools/vendor/gltf-validator/gltf-validator.json was not found above " + AppContext.BaseDirectory);
        return string.Empty;
    }
}
