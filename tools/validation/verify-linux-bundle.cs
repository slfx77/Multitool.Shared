#:property PublishAot=false
#:property UseSharedCompilation=false
// Read the published format-6 .NET bundle without loading the application's code.
// Manifest and FileEntry layouts: dotnet/runtime, src/installer/managed/Microsoft.NET.HostModel/Bundle.
using System.IO.Compression;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;

try
{
    Verify(args);
    return 0;
}
catch (Exception ex) when (ex is InvalidDataException or IOException or ArgumentException or BadImageFormatException)
{
    Console.Error.WriteLine("Bundle validation failed. " + ex.Message);
    return 1;
}

static void Verify(string[] args)
{
    if (args.Length != 2)
        throw new ArgumentException("Expected the published executable and its archive-properties log.");

    string app = Path.GetFileName(args[0]);
    var properties = new Dictionary<string, string>(StringComparer.Ordinal);
    foreach (string line in File.ReadLines(args[1]))
    {
        string[] pair = line.Split('=', 2);
        if (pair.Length != 2 || !properties.TryAdd(pair[0], pair[1]))
            throw new InvalidDataException("Invalid or duplicate archive property.");
    }
    string Revision(string repo)
    {
        if (!properties.TryGetValue($"-p:Multitool{repo}Revision", out string? sha) ||
            sha.Length is not (40 or 64) || !sha.All(char.IsAsciiHexDigitLower))
            throw new InvalidDataException($"Invalid {repo} revision.");
        return sha;
    }

    var required = new HashSet<string>(StringComparer.Ordinal)
    {
        app + ".dll", "Slfx77.Multitool.Core.dll", "Slfx77.Multitool.Media.dll", "Slfx77.Multitool.Media.Processing.dll"
    };
    if (app == "BethesdaMultitool")
    {
        required.Add("BethesdaMultitool.Core.dll");
        required.Add("DDXConv.dll");
    }
    var seen = new HashSet<string>(StringComparer.Ordinal);
    byte[] file = File.ReadAllBytes(args[0]);
    byte[] marker = Convert.FromHexString("8B1202B96A612038727B930214D7A03213F5B9E6EFAE3318EE3B2DCE24B36AAE");
    int offset = file.AsSpan().IndexOf(marker);
    if (offset < 8 || !file.AsSpan().StartsWith("\u007fELF"u8))
        throw new InvalidDataException("Missing ELF or .NET bundle marker.");
    using var reader = new BinaryReader(new MemoryStream(file, writable: false));
    reader.BaseStream.Position = offset - 8;
    long manifest = reader.ReadInt64();
    if (manifest <= offset || manifest >= file.Length)
        throw new InvalidDataException("Invalid bundle header offset.");
    reader.BaseStream.Position = manifest;
    if (reader.ReadUInt32() != 6 || reader.ReadUInt32() != 0)
        throw new InvalidDataException("Expected bundle format 6.0.");
    int count = reader.ReadInt32();
    _ = reader.ReadString(); // Bundle ID
    reader.BaseStream.Position += 5 * sizeof(long); // deps.json, runtimeconfig.json, flags
    Console.WriteLine($"{app} SHA256 {Convert.ToHexStringLower(SHA256.HashData(file))}");
    for (int i = 0; i < count; i++)
    {
        long start = reader.ReadInt64(), length = reader.ReadInt64(), compressed = reader.ReadInt64();
        byte type = reader.ReadByte();
        string name = reader.ReadString();
        // The composite ReadyToRun image carries the SDK version. Check its managed components.
        if (type != 1 || !name.EndsWith(".dll", StringComparison.Ordinal) || name == app + ".r2r.dll")
            continue;
        string? repo = name.StartsWith("Slfx77.Multitool.", StringComparison.Ordinal) ? "Shared"
            : name == "DDXConv.dll" ? "Ddx" : name.StartsWith(app + ".", StringComparison.Ordinal) ? "App" : null;
        if (repo is null) continue;
        if (!seen.Add(name) || start <= 0 || length is <= 0 or > 268435456 || compressed < 0 ||
            start > manifest - (compressed == 0 ? length : compressed))
            throw new InvalidDataException($"Duplicate or invalid bundle member {name}.");
        using var raw = new MemoryStream(file, (int)start, (int)(compressed == 0 ? length : compressed), false);
        byte[] bytes = new byte[length];
        using Stream content = compressed == 0 ? raw : new DeflateStream(raw, CompressionMode.Decompress);
        content.ReadExactly(bytes);
        if (content.ReadByte() != -1) throw new InvalidDataException($"Length mismatch for {name}.");
        string version = ReadVersion(bytes, name);
        string expected = Revision(repo);
        if (!version.EndsWith("+" + expected, StringComparison.Ordinal))
            throw new InvalidDataException($"{name} names {version}, expected {repo} +{expected}.");
        Console.WriteLine($"{name} {version}");
    }
    required.ExceptWith(seen);
    if (required.Count > 0) throw new InvalidDataException("Missing assemblies: " + string.Join(", ", required));
}

static string ReadVersion(byte[] bytes, string name)
{
    using var pe = new PEReader(new MemoryStream(bytes, writable: false));
    var metadata = pe.GetMetadataReader();
    var assembly = metadata.GetAssemblyDefinition();
    if (metadata.GetString(assembly.Name) + ".dll" != name)
        throw new InvalidDataException($"Assembly name mismatch for {name}.");
    foreach (var handle in assembly.GetCustomAttributes())
    {
        var attribute = metadata.GetCustomAttribute(handle);
        if (attribute.Constructor.Kind != HandleKind.MemberReference) continue;
        var parent = metadata.GetMemberReference((MemberReferenceHandle)attribute.Constructor).Parent;
        if (parent.Kind != HandleKind.TypeReference) continue;
        var type = metadata.GetTypeReference((TypeReferenceHandle)parent);
        if (metadata.GetString(type.Namespace) != "System.Reflection" ||
            metadata.GetString(type.Name) != "AssemblyInformationalVersionAttribute") continue;
        var value = metadata.GetBlobReader(attribute.Value);
        if (value.ReadUInt16() == 1 && value.ReadSerializedString() is string version) return version;
    }
    throw new InvalidDataException($"Missing informational version in {name}.");
}
