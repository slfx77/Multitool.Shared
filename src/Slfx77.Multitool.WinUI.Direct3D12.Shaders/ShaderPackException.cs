// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Reports that bytecode cannot come from a pack: the pack is missing or rejected, or it lacks a key.</summary>
/// <remarks>
///     There is no second source of bytecode behind a pack, so this is the error an application shows and logs instead of
///     drawing: it names the inventory, the pack file and, for a lookup, the key, with the reason.
/// </remarks>
#pragma warning disable CA1032, RCS1194 // The inventory, file and reason are the contract; message-only constructors cannot supply it.
public sealed class ShaderPackException : InvalidOperationException
{
    /// <summary>Records what failed and why.</summary>
    /// <param name="inventoryIdentifier">The inventory whose bytecode was wanted.</param>
    /// <param name="packPath">The pack file or other origin read, or null when the inventory has no pack loaded.</param>
    /// <param name="key">The permutation key looked up, or null when the failure concerns the whole pack.</param>
    /// <param name="reason">Why the bytecode cannot be served.</param>
    /// <param name="innerException">The failure that rejected the pack, or null.</param>
    /// <exception cref="ArgumentException">The identifier or reason is blank.</exception>
    public ShaderPackException(string inventoryIdentifier, string? packPath, string? key, string reason,
        Exception? innerException = null)
        : base(Describe(inventoryIdentifier, packPath, key, reason), innerException)
    {
        InventoryIdentifier = inventoryIdentifier;
        PackPath = packPath;
        Key = key;
        Reason = reason;
    }

    /// <summary>Gets the inventory whose bytecode was wanted.</summary>
    public string InventoryIdentifier { get; }

    /// <summary>Gets the pack file or other origin read, or null when the inventory has no pack loaded.</summary>
    public string? PackPath { get; }

    /// <summary>Gets the permutation key looked up, or null when the failure concerns the whole pack.</summary>
    public string? Key { get; }

    /// <summary>Gets why the bytecode cannot be served.</summary>
    public string Reason { get; }

    /// <summary>Checks the arguments and writes the message.</summary>
    /// <param name="inventoryIdentifier">The inventory.</param>
    /// <param name="packPath">The pack file, or null.</param>
    /// <param name="key">The key, or null.</param>
    /// <param name="reason">The reason.</param>
    /// <returns>One sentence naming everything known.</returns>
    private static string Describe(string inventoryIdentifier, string? packPath, string? key, string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(inventoryIdentifier);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        var file = packPath is null ? "no pack loaded" : $"pack '{packPath}'";
        var lookup = key is null ? string.Empty : $", key '{key}'";
        return $"Shader inventory '{inventoryIdentifier}', {file}{lookup}: {reason}";
    }
}
#pragma warning restore CA1032, RCS1194
