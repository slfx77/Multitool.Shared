// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains one reader-expanded RGBA entry without further conversion or transparency processing.</summary>
/// <param name="R">The exact expanded red byte.</param>
/// <param name="G">The exact expanded green byte.</param>
/// <param name="B">The exact expanded blue byte.</param>
/// <param name="A">The exact reader-supplied alpha byte; separate transparency declarations do not alter it.</param>
public readonly record struct ScenePaletteEntry(byte R, byte G, byte B, byte A);
