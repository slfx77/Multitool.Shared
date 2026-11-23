using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Slfx77.Multitool.DevTools;

/// <summary>Reads and writes deterministic, UTF-8 analysis artifacts.</summary>
public static class ReportJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    /// <summary>Reads a required JSON artifact and rejects an empty document.</summary>
    public static T Read<T>(string path)
    {
        return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options)
               ?? throw new InvalidDataException($"Empty JSON document: {path}");
    }

    /// <summary>Writes an artifact through a sibling temporary file before replacement.</summary>
    public static void Write<T>(string path, T value)
    {
        WriteText(path, JsonSerializer.Serialize(value, Options) + "\n");
    }

    /// <summary>Writes text atomically without byte-order markers or timestamp metadata.</summary>
    public static void WriteText(string path, string value)
    {
        var fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        var temporary = fullPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, value, new UTF8Encoding(false));
            File.Move(temporary, fullPath, true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    /// <summary>Returns an uppercase SHA-256 fingerprint of exact UTF-8 source text.</summary>
    public static string Hash(string value)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    }

    /// <summary>Returns a SHA-256 fingerprint of original file bytes, including any byte-order marker.</summary>
    public static string HashFile(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }
}
