using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace Slfx77.Multitool.Media.Validation;

/// <summary>The pinned Khronos glTF Validator release: the single source of truth shared with the restore tool.</summary>
/// <remarks>
///     Parsed from tools/vendor/gltf-validator/gltf-validator.json, which Media embeds. Every size and SHA-256 was
///     measured by Multitool because upstream publishes no digests. The payload itself is never committed, packaged or
///     redistributed; the pin records why (its embedded notices are incomplete) and restoration happens per user.
/// </remarks>
public sealed class GltfValidatorPin
{
    private const string PinContext = "The glTF Validator pin";
    private static readonly string[] SupportedRuntimeIdentifiers = ["win-x64", "linux-x64", "osx-x64"];

    /// <summary>Retains a pin already validated by <see cref="Parse" />.</summary>
    /// <param name="tool">The tool identifier.</param>
    /// <param name="version">The pinned version.</param>
    /// <param name="tag">The upstream release tag.</param>
    /// <param name="commit">The tagged source commit.</param>
    /// <param name="platforms">The validated platform table keyed by runtime identifier.</param>
    private GltfValidatorPin(string tool, string version, string tag, string commit,
        IReadOnlyDictionary<string, GltfValidatorPlatform> platforms)
    {
        Tool = tool;
        Version = version;
        Tag = tag;
        Commit = commit;
        Platforms = platforms;
    }

    /// <summary>The tool identifier, gltf-validator.</summary>
    public string Tool { get; }

    /// <summary>The pinned version, as printed by the validator's banner and written into its reports.</summary>
    public string Version { get; }

    /// <summary>The upstream release tag.</summary>
    public string Tag { get; }

    /// <summary>The full lowercase SHA-1 of the tagged upstream source commit.</summary>
    public string Commit { get; }

    /// <summary>The pinned platforms keyed by runtime identifier (win-x64, linux-x64, osx-x64).</summary>
    public IReadOnlyDictionary<string, GltfValidatorPlatform> Platforms { get; }

    /// <summary>Finds the pinned payload for one runtime identifier.</summary>
    /// <param name="runtimeIdentifier">A runtime identifier such as win-x64.</param>
    /// <param name="platform">The pinned platform when present.</param>
    /// <returns>Whether the pin has a payload for the identifier.</returns>
    public bool TryGetPlatform(string runtimeIdentifier, [NotNullWhen(true)] out GltfValidatorPlatform? platform)
    {
        ArgumentNullException.ThrowIfNull(runtimeIdentifier);
        return Platforms.TryGetValue(runtimeIdentifier, out platform);
    }

    /// <summary>Validates a pin document with the same rules as the restore tool.</summary>
    /// <param name="utf8Json">The complete UTF-8 pin document.</param>
    /// <returns>The validated pin.</returns>
    /// <exception cref="InvalidDataException">
    ///     The document is malformed, repeats a property, or names an unsafe
    ///     path, digest, archive or URL.
    /// </exception>
    internal static GltfValidatorPin Parse(ReadOnlySpan<byte> utf8Json)
    {
        using var document = GltfValidatorJson.Parse(utf8Json, PinContext);
        var root = GltfValidatorJson.Object(document.RootElement, PinContext);
        if (GltfValidatorJson.RequiredInteger(root, "schemaVersion", PinContext) != 1)
        {
            throw new InvalidDataException("Only glTF Validator pin schemaVersion 1 is supported.");
        }

        var tool = GltfValidatorJson.RequiredString(root, "tool", PinContext);
        if (!string.Equals(tool, "gltf-validator", StringComparison.Ordinal))
        {
            throw new InvalidDataException($"The pin describes '{tool}', not 'gltf-validator'.");
        }

        var version = GltfValidatorJson.RequiredString(root, "version", PinContext);
        if (!IsSafeName(version) || version.Contains("..", StringComparison.Ordinal))
        {
            throw new InvalidDataException($"The pinned version is not a safe directory name: {version}");
        }

        var tag = GltfValidatorJson.RequiredString(root, "tag", PinContext);
        var commit = GltfValidatorJson.RequiredString(root, "commit", PinContext);
        if (!IsLowerHex(commit, 40))
        {
            throw new InvalidDataException("The pinned commit must be a full lowercase SHA-1.");
        }

        var platformsElement = GltfValidatorJson.Required(root, "platforms", JsonValueKind.Object, PinContext);
        var platforms = new Dictionary<string, GltfValidatorPlatform>(StringComparer.Ordinal);
        foreach (var (runtimeIdentifier, entry) in GltfValidatorJson.Object(platformsElement, "The pin's platforms"))
        {
            if (Array.IndexOf(SupportedRuntimeIdentifiers, runtimeIdentifier) < 0)
            {
                throw new InvalidDataException($"Unknown runtime identifier in the pin: {runtimeIdentifier}");
            }

            platforms.Add(runtimeIdentifier, ParsePlatform(runtimeIdentifier, entry));
        }

        if (platforms.Count == 0)
        {
            throw new InvalidDataException("The pin lists no platforms.");
        }

        return new GltfValidatorPin(tool, version, tag, commit,
            new ReadOnlyDictionary<string, GltfValidatorPlatform>(platforms));
    }

    /// <summary>Validates one platform entry: archive identity, download URL and the exact member table.</summary>
    /// <param name="runtimeIdentifier">The supported identifier keying the entry.</param>
    /// <param name="entry">The entry value.</param>
    /// <returns>The validated platform.</returns>
    /// <exception cref="InvalidDataException">The entry is incomplete or unsafe.</exception>
    private static GltfValidatorPlatform ParsePlatform(string runtimeIdentifier, JsonElement entry)
    {
        var context = "Platform " + runtimeIdentifier;
        var properties = GltfValidatorJson.Object(entry, context);
        var archive = GltfValidatorJson.RequiredString(properties, "archive", context);
        if (!IsSafeName(archive) ||
            !(archive.EndsWith(".zip", StringComparison.Ordinal) ||
              archive.EndsWith(".tar.xz", StringComparison.Ordinal)))
        {
            throw new InvalidDataException($"{context} archive must be a plain .zip or .tar.xz file name: {archive}");
        }

        var urlText = GltfValidatorJson.RequiredString(properties, "url", context);
        if (!Uri.TryCreate(urlText, UriKind.Absolute, out var url) ||
            !string.Equals(url.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal) ||
            !urlText.StartsWith("https://github.com/", StringComparison.Ordinal) ||
            !string.Equals(url.Host, "github.com", StringComparison.Ordinal) || url.UserInfo.Length != 0 ||
            !url.IsDefaultPort || !url.AbsolutePath.EndsWith("/" + archive, StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"{context} url must be an https://github.com/ URL ending in the archive name.");
        }

        var bytes = GltfValidatorJson.RequiredInteger(properties, "bytes", context);
        var sha256 = GltfValidatorJson.RequiredString(properties, "sha256", context);
        if (bytes <= 0 || !IsLowerHex(sha256, 64))
        {
            throw new InvalidDataException($"{context} needs a positive byte count and a lowercase SHA-256.");
        }

        long? assetId = null;
        if (properties.TryGetValue("assetId", out var assetElement) && assetElement.ValueKind != JsonValueKind.Null)
        {
            assetId = GltfValidatorJson.Integer(assetElement, "assetId", context);
        }

        var membersElement = GltfValidatorJson.Required(properties, "members", JsonValueKind.Object, context);
        var members = ParseMembers(membersElement, context);
        var executable = members.Single(member => member.Executable);
        return new GltfValidatorPlatform(runtimeIdentifier, archive, url, assetId, bytes, sha256, members, executable);
    }

    /// <summary>Validates a member table: safe unique paths, digests, sizes and exactly one executable.</summary>
    /// <param name="element">The members object.</param>
    /// <param name="context">The platform context used in error messages.</param>
    /// <returns>The members in document order.</returns>
    /// <exception cref="InvalidDataException">A member is unsafe or the executable count is not one.</exception>
    private static ReadOnlyCollection<GltfValidatorPinMember> ParseMembers(JsonElement element, string context)
    {
        var members = new List<GltfValidatorPinMember>();
        var folded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // The dictionary refuses repeated names; enumerating the element itself keeps document order.
        _ = GltfValidatorJson.Object(element, context + " members");
        foreach (var property in element.EnumerateObject())
        {
            var path = GltfValidatorJson.PropertyName(property, context + " members");
            var value = property.Value;
            var memberContext = $"{context} member {path}";
            if (!IsSafeRelativePath(path))
            {
                throw new InvalidDataException($"{memberContext} is not a safe relative forward-slash path.");
            }

            if (!folded.Add(path))
            {
                throw new InvalidDataException($"{memberContext} collides with another member when case is ignored.");
            }

            var properties = GltfValidatorJson.Object(value, memberContext);
            var bytes = GltfValidatorJson.RequiredInteger(properties, "bytes", memberContext);
            var sha256 = GltfValidatorJson.RequiredString(properties, "sha256", memberContext);
            var executable = GltfValidatorJson.RequiredBoolean(properties, "executable", memberContext);
            if (bytes < 0 || !IsLowerHex(sha256, 64))
            {
                throw new InvalidDataException(
                    $"{memberContext} needs a nonnegative byte count and a lowercase SHA-256.");
            }

            members.Add(new GltfValidatorPinMember(path, bytes, sha256, executable));
        }

        if (members.Count(member => member.Executable) != 1)
        {
            throw new InvalidDataException($"{context} must mark exactly one member executable.");
        }

        var directories = new HashSet<string>(StringComparer.Ordinal);
        foreach (var member in members)
        {
            for (var index = member.Path.IndexOf('/', StringComparison.Ordinal);
                 index >= 0;
                 index = member.Path.IndexOf('/', index + 1))
            {
                directories.Add(member.Path[..index]);
            }
        }

        foreach (var member in members)
        {
            if (directories.Contains(member.Path))
            {
                throw new InvalidDataException($"{context} member {member.Path} is also used as a directory.");
            }
        }

        return members.AsReadOnly();
    }

    /// <summary>Accepts a relative forward-slash path that cannot escape, alias or name a drive or device stream.</summary>
    /// <param name="path">The candidate member path.</param>
    /// <returns>Whether every segment is a nonempty plain name.</returns>
    private static bool IsSafeRelativePath(string path)
    {
        if (path.Length == 0 || path[0] == '/')
        {
            return false;
        }

        foreach (var character in path)
        {
            if (character < ' ' || "\\:*?\"<>|".Contains(character, StringComparison.Ordinal))
            {
                return false;
            }
        }

        foreach (var segment in path.Split('/'))
        {
            if (segment.Length == 0 || segment is "." or "..")
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    ///     Accepts an ASCII name that starts with a letter or digit and continues with letters, digits,
    ///     periods, hyphens or underscores.
    /// </summary>
    /// <param name="value">The candidate version or archive name.</param>
    /// <returns>Whether the name is safe as a single directory or file name.</returns>
    private static bool IsSafeName(string value)
    {
        if (value.Length == 0 || !char.IsAsciiLetterOrDigit(value[0]))
        {
            return false;
        }

        foreach (var character in value)
        {
            if (!char.IsAsciiLetterOrDigit(character) && character is not '.' and not '_' and not '-')
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Accepts exactly <paramref name="length" /> lowercase hexadecimal digits.</summary>
    /// <param name="value">The candidate digest.</param>
    /// <param name="length">The required digit count.</param>
    /// <returns>Whether the value is a lowercase digest of that length.</returns>
    private static bool IsLowerHex(string value, int length)
    {
        if (value.Length != length)
        {
            return false;
        }

        foreach (var character in value)
        {
            if (!char.IsAsciiDigit(character) && character is not (>= 'a' and <= 'f'))
            {
                return false;
            }
        }

        return true;
    }
}
