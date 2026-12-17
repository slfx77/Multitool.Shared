// SPDX-License-Identifier: 0BSD
using Windows.UI;

namespace Slfx77.Multitool.WinUI.Layouts;

/// <summary>The colors a game draws its own text in. They come from the game, so they don't follow the window's theme.</summary>
/// <param name="Ink">The text.</param>
/// <param name="Background">The screen behind it.</param>
/// <param name="Edge">The screen's edge.</param>
/// <param name="Conditional">A choice the game shows only under conditions.</param>
/// <param name="Pointed">The fill under a choice the pointer is on.</param>
/// <param name="PointedInk">The text of that choice.</param>
public sealed record GameTextColors(Color Ink, Color Background, Color Edge, Color Conditional, Color Pointed, Color PointedInk);
