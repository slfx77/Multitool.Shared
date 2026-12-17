namespace Slfx77.Multitool.Media.MemoryCards;

/// <summary>How an icon is looked at.</summary>
/// <param name="Turn">How far the icon is turned about its upright axis, in radians.</param>
/// <param name="Time">The moment of its animation, in the animation's frames.</param>
/// <param name="ShowsBackground">Whether the background its save asks for is drawn. Without it, the picture is transparent around the icon.</param>
public readonly record struct Ps2IconView(float Turn, float Time, bool ShowsBackground = true)
{
    private const float StartTurn = 0.6f;

    /// <summary>The view an icon opens with: turned a little, at the moment its animation starts.</summary>
    /// <param name="model">The icon.</param>
    /// <returns>The view.</returns>
    public static Ps2IconView Start(Ps2IconModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        return new Ps2IconView(StartTurn, Ps2IconMotion.Wrap(model.Animation, model.Animation.Offset));
    }
}
