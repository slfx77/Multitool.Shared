using System.Text.Json;
using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Declares metadata scalar types so published applications need no runtime reflection.</summary>
/// <remarks>The partial declaration is required by the System.Text.Json source generator.</remarks>
[JsonSerializable(typeof(string))]
[JsonSerializable(typeof(bool))]
[JsonSerializable(typeof(byte))]
[JsonSerializable(typeof(sbyte))]
[JsonSerializable(typeof(short))]
[JsonSerializable(typeof(ushort))]
[JsonSerializable(typeof(int))]
[JsonSerializable(typeof(uint))]
[JsonSerializable(typeof(long))]
[JsonSerializable(typeof(ulong))]
[JsonSerializable(typeof(float))]
[JsonSerializable(typeof(double))]
[JsonSerializable(typeof(decimal))]
[JsonSerializable(typeof(JsonElement))]
internal sealed partial class SceneJsonContext : JsonSerializerContext;
