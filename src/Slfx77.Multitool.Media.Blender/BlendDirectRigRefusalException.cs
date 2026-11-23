// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Separates a known unsupported direct-action structure from cancellation and genuine failures.</summary>
internal sealed class BlendDirectRigRefusalException(string message) : Exception(message);
