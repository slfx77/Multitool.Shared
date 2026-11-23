namespace Slfx77.Multitool.Core.Inspection;

/// <summary>Constant-scratch analytic cylinder-footprint tests adapted from Bethesda's horizontal walk collision.</summary>
/// <remarks>
///     All positions are binary64 and relative to the eye. Degeneracy uses exact zero; the entering test has
///     only a dimensionless rounding allowance, never a fixed document-unit length threshold.
/// </remarks>
internal static class SceneWalkGeometry
{
    /// <summary>Admits floor faces at most sixty degrees from horizontal, including the shared wall/ground overlap.</summary>
    internal static bool IsGround(SceneWalkVector a, SceneWalkVector b, SceneWalkVector c, SceneWalkVector up)
    {
        var normal = SceneWalkVector.Cross(b - a, c - a);
        var lengthSquared = normal.LengthSquared;
        var vertical = SceneWalkVector.Dot(normal, up);
        return lengthSquared > 0 && 4 * vertical * vertical >= lengthSquared;
    }

    /// <summary>Clips a steep face to the caller's body interval before sweeping its projected edges and endpoints.</summary>
    /// <param name="a">First triangle point in eye-relative walk coordinates.</param>
    /// <param name="b">Second triangle point in eye-relative walk coordinates.</param>
    /// <param name="c">Third triangle point in eye-relative walk coordinates.</param>
    /// <param name="minimumHeight">Signed lower body plane relative to the eye.</param>
    /// <param name="maximumHeight">Signed upper body plane relative to the eye.</param>
    /// <param name="start">Current horizontal center, with zero height.</param>
    /// <param name="move">Remaining horizontal displacement, with zero height.</param>
    /// <param name="radius">Positive footprint radius in document units.</param>
    /// <param name="time">Earliest contact fraction in the closed unit interval, or positive infinity.</param>
    /// <param name="normal">Unit horizontal normal opposing entry, or zero when there is no contact.</param>
    internal static bool TryTriangle(SceneWalkVector a, SceneWalkVector b, SceneWalkVector c,
        double minimumHeight, double maximumHeight, SceneWalkVector start, SceneWalkVector move, double radius,
        out double time, out SceneWalkVector normal)
    {
        time = double.PositiveInfinity;
        normal = default;
        var face = SceneWalkVector.Cross(b - a, c - a);
        var lengthSquared = face.LengthSquared;
        if (lengthSquared == 0 || 2 * face.Z * face.Z >= lengthSquared ||
            Math.Max(a.Z, Math.Max(b.Z, c.Z)) < minimumHeight || Math.Min(a.Z, Math.Min(b.Z, c.Z)) > maximumHeight)
        {
            return false;
        }

        Span<SceneWalkVector> first = stackalloc SceneWalkVector[6];
        Span<SceneWalkVector> second = stackalloc SceneWalkVector[6];
        first[0] = a;
        first[1] = b;
        first[2] = c;
        var count = Clip(first[..3], second, minimumHeight, true);
        if (count < 2)
        {
            return false;
        }

        count = Clip(second[..count], first, maximumHeight, false);
        if (count < 2)
        {
            return false;
        }

        for (var index = 0; index < count; index++)
        {
            var point = first[index];
            var next = first[(index + 1) % count];
            if (!TrySegment(start, move, radius, new SceneWalkVector(point.X, point.Y, 0),
                    new SceneWalkVector(next.X, next.Y, 0),
                    out var candidate, out var candidateNormal) || candidate >= time)
            {
                continue;
            }

            time = candidate;
            normal = candidateNormal;
        }

        return double.IsFinite(time);
    }

    /// <summary>Clips an ordered convex polygon against one closed height plane without flattening low or high edges.</summary>
    private static int Clip(ReadOnlySpan<SceneWalkVector> input, Span<SceneWalkVector> output, double plane, bool above)
    {
        var count = 0;
        var previous = input[^1];
        var previousInside = above ? previous.Z >= plane : previous.Z <= plane;
        foreach (var current in input)
        {
            var inside = above ? current.Z >= plane : current.Z <= plane;
            if (inside != previousInside)
            {
                var fraction = Math.Clamp((plane - previous.Z) / (current.Z - previous.Z), 0, 1);
                var point = previous + (current - previous) * fraction;
                output[count++] = new SceneWalkVector(point.X, point.Y, plane);
            }

            if (inside)
            {
                output[count++] = current;
            }

            previous = current;
            previousInside = inside;
        }

        return count;
    }

    /// <summary>Tests the capsule formed by a segment plus the footprint radius, preserving inward-only initial contacts.</summary>
    private static bool TrySegment(SceneWalkVector start, SceneWalkVector move, double radius,
        SceneWalkVector a, SceneWalkVector b, out double time, out SceneWalkVector normal)
    {
        time = double.PositiveInfinity;
        normal = default;
        var edge = b - a;
        var squared = edge.LengthSquared;
        if (squared == 0)
        {
            TestEndpoint(start, move, radius, a, ref time, ref normal);
            return double.IsFinite(time);
        }

        var length = Math.Sqrt(squared);
        var tangent = edge * (1 / length);
        var side = new SceneWalkVector(-tangent.Y, tangent.X, 0);
        var relative = start - a;
        var closest = a + edge * Math.Clamp(SceneWalkVector.Dot(relative, edge) / squared, 0, 1);
        var initial = start - closest;
        if (initial.LengthSquared <= radius * radius)
        {
            var initialNormal = initial.LengthSquared > 0 ? initial.Normalized() : side;
            if (initial.LengthSquared == 0 && SceneWalkVector.Dot(move, initialNormal) > 0)
            {
                initialNormal = initialNormal * -1;
            }

            if (Entering(move, initialNormal))
            {
                time = 0;
                normal = initialNormal;
            }
        }

        var signedDistance = SceneWalkVector.Dot(relative, side);
        var signedVelocity = SceneWalkVector.Dot(move, side);
        if (signedVelocity != 0)
        {
            TestSide(start, move, a, tangent, length, side, radius, signedDistance, signedVelocity, ref time,
                ref normal);
            TestSide(start, move, a, tangent, length, side * -1, -radius, signedDistance, signedVelocity, ref time,
                ref normal);
        }

        TestEndpoint(start, move, radius, a, ref time, ref normal);
        TestEndpoint(start, move, radius, b, ref time, ref normal);
        return double.IsFinite(time);
    }

    /// <summary>Checks entry through one offset side line only where its point projects onto the original segment.</summary>
    private static void TestSide(SceneWalkVector start, SceneWalkVector move, SceneWalkVector a,
        SceneWalkVector tangent,
        double length, SceneWalkVector normal, double target, double distance, double velocity,
        ref double bestTime, ref SceneWalkVector bestNormal)
    {
        var time = (target - distance) / velocity;
        if (time < 0 || time > 1 || time >= bestTime || !Entering(move, normal))
        {
            return;
        }

        var along = SceneWalkVector.Dot(start - a + move * time, tangent);
        if (along < 0 || along > length)
        {
            return;
        }

        bestTime = time;
        bestNormal = normal;
    }

    /// <summary>
    ///     Solves endpoint entry using perpendicular distance, avoiding cancellation in a long sweep's quadratic
    ///     discriminant.
    /// </summary>
    private static void TestEndpoint(SceneWalkVector start, SceneWalkVector move, double radius,
        SceneWalkVector endpoint,
        ref double bestTime, ref SceneWalkVector bestNormal)
    {
        var length = Math.Sqrt(move.LengthSquared);
        if (length == 0)
        {
            return;
        }

        var direction = move * (1 / length);
        var relative = start - endpoint;
        var initialSquared = relative.LengthSquared;
        if (initialSquared <= radius * radius)
        {
            var initialNormal = initialSquared > 0 ? relative.Normalized() : direction * -1;
            if (Entering(move, initialNormal) && bestTime > 0)
            {
                bestTime = 0;
                bestNormal = initialNormal;
            }

            return;
        }

        var along = SceneWalkVector.Dot(relative, direction);
        var perpendicular = relative.X * direction.Y - relative.Y * direction.X;
        var discriminant = radius * radius - perpendicular * perpendicular;
        if (discriminant <= 0)
        {
            return;
        }

        var halfChord = Math.Sqrt(discriminant);
        var distance = -along - halfChord;
        if (distance < 0 || distance > length)
        {
            return;
        }

        var time = distance / length;
        if (time >= bestTime)
        {
            return;
        }

        var normal = (new SceneWalkVector(direction.Y * perpendicular, -direction.X * perpendicular, 0) -
                      direction * halfChord).Normalized();
        if (!Entering(move, normal))
        {
            return;
        }

        bestTime = time;
        bestNormal = normal;
    }

    /// <summary>Ignores only angular rounding noise at tangency; the allowance scales with the requested movement length.</summary>
    private static bool Entering(SceneWalkVector move, SceneWalkVector normal)
    {
        return SceneWalkVector.Dot(move, normal) < -Math.Sqrt(move.LengthSquared) * 1e-14;
    }
}
