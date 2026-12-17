using System.Numerics;

namespace Slfx77.Multitool.Media.MemoryCards;

/// <summary>Moves an icon between its shapes.</summary>
public static class Ps2IconMotion
{
    // The console draws sixty pictures a second, and an animation's speed is counted in those.
    private const double PicturesPerSecond = 60;

    /// <summary>Whether an icon moves: it has more than one shape, and its animation names only shapes it has.</summary>
    /// <param name="model">The icon.</param>
    /// <returns>Whether playing it changes anything.</returns>
    public static bool Moves(Ps2IconModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        return model.Shapes.Count > 1 && model.Animation.Length > 1 && model.Animation.Tracks.Count > 0 &&
               model.Animation.Tracks.All(track => track.Shape >= 0 && track.Shape < model.Shapes.Count);
    }

    /// <summary>The moment an animation reaches after some time has passed. It starts again at its end.</summary>
    /// <param name="animation">The animation.</param>
    /// <param name="time">The moment it was at, in its frames.</param>
    /// <param name="elapsed">The time that has passed.</param>
    /// <returns>The new moment, in its frames.</returns>
    public static float Advance(Ps2IconAnimation animation, float time, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(animation);
        return Wrap(animation, time + elapsed.TotalSeconds * PicturesPerSecond * animation.Speed);
    }

    /// <summary>The same moment within one round of an animation.</summary>
    /// <param name="animation">The animation.</param>
    /// <param name="time">Any moment, in its frames.</param>
    /// <returns>The moment, from zero up to the animation's length.</returns>
    public static float Wrap(Ps2IconAnimation animation, double time)
    {
        ArgumentNullException.ThrowIfNull(animation);
        if (animation.Length <= 0 || !double.IsFinite(time))
        {
            return 0;
        }

        var rest = (float)(time % animation.Length);
        return rest < 0 ? rest + animation.Length : rest;
    }

    /// <summary>The positions of an icon's vertices at one moment: the sum of its weighted shapes.</summary>
    /// <param name="model">The icon.</param>
    /// <param name="time">The moment, in the animation's frames.</param>
    /// <param name="positions">Receives one position for each vertex.</param>
    internal static void Pose(Ps2IconModel model, float time, Span<Vector3> positions)
    {
        positions.Clear();
        var total = 0f;
        if (Moves(model))
        {
            foreach (var track in model.Animation.Tracks)
            {
                var weight = WeightAt(track.Keys, time);
                var shape = model.Shapes[track.Shape];
                total += weight;
                for (var vertex = 0; weight > 0 && vertex < positions.Length; vertex++)
                {
                    positions[vertex] += shape[vertex] * weight;
                }
            }
        }

        if (total > 0)
        {
            return;
        }

        for (var vertex = 0; vertex < positions.Length; vertex++)
        {
            positions[vertex] = model.Shapes[0][vertex];
        }
    }

    // Between two keys the weight changes evenly; before the first and after the last it stays.
    private static float WeightAt(IReadOnlyList<Ps2IconKeyFrame> keys, float time)
    {
        if (keys.Count == 0)
        {
            return 0;
        }

        var next = 0;
        while (next < keys.Count && keys[next].Time < time)
        {
            next++;
        }

        if (next == 0 || next == keys.Count)
        {
            return Share(keys[Math.Min(next, keys.Count - 1)].Weight);
        }

        var (before, after) = (keys[next - 1], keys[next]);
        return Share(float.Lerp(before.Weight, after.Weight, (time - before.Time) / (after.Time - before.Time)));
    }

    private static float Share(float weight) => float.IsFinite(weight) ? Math.Clamp(weight, 0, 1) : 0;
}
