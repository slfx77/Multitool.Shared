// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>
///     Checks the dense sampling times both writers' acceptance uses: every key exactly, equal steps between, the
///     clip's ends, nothing outside the clip, and a bounded size.
/// </summary>
public sealed class SceneDenseSampleScheduleTests
{
    /// <summary>Keys that are not dyadic fractions keep their exact bits and are never recomputed.</summary>
    [Fact]
    public void EveryKeyTimeIsScheduledBitForBit()
    {
        float[] keys = [.1f, 1f / 3, .7f, MathF.BitIncrement(.7f)];
        var schedule = Build(1f, keys);
        var bits = schedule.Times.ToArray().Select(BitConverter.SingleToInt32Bits).ToHashSet();
        foreach (var key in keys)
        {
            Assert.Contains(BitConverter.SingleToInt32Bits(key), bits);
        }

        Assert.Equal(0f, schedule.Times[0]);
        Assert.Equal(1f, schedule.Times[^1]);
        Assert.Equal(4, schedule.DistinctKeyCount);
    }

    /// <summary>A one-second span holds 32 equal steps: 31 interior times at exact multiples of 1/32.</summary>
    [Fact]
    public void AdjacentKeysAreSplitIntoThePlannedStepCount()
    {
        var schedule = Build(null, [0f, 1f]);
        Assert.Equal(32, SceneDenseSampleSchedule.StepsPerSpan);
        Assert.Equal(SceneDenseSampleSchedule.StepsPerSpan + 1, schedule.Count);
        for (var step = 0; step <= SceneDenseSampleSchedule.StepsPerSpan; step++)
        {
            Assert.Equal(step / 32f, schedule.Times[step]);
        }

        var two = Build(null, [0f, .5f, 2f]);
        Assert.Equal(2 * SceneDenseSampleSchedule.StepsPerSpan + 1, two.Count);
    }

    /// <summary>Awkward and Float32-adjacent keys still give strictly ascending, distinct times.</summary>
    [Fact]
    public void TimesAreStrictlyAscendingAndDistinct()
    {
        var schedule = Build(3f, [0f, .1f, .3f, 1f, MathF.BitIncrement(1f), 2.7f]);
        var times = schedule.Times;
        for (var index = 1; index < times.Length; index++)
        {
            Assert.True(times[index] > times[index - 1], $"time {index} does not ascend");
        }

        // Seven points (the keys and the end 3) make six spans. The span [1, 1 + ulp] has no Float32 interior, so
        // it adds no step and no duplicate; the other five add 31 each.
        Assert.Equal(7 + 5 * 31, schedule.Count);
        Assert.Equal(0f, times[0]);
        Assert.Equal(3f, times[^1]);
    }

    /// <summary>Repeated keys in any order across channels give the same schedule as their sorted union.</summary>
    [Fact]
    public void RepeatedAndUnorderedKeysAreOneSortedUnion()
    {
        var messy = Build(null, [.5f, 0f, .25f, .25f], [], [.25f, .5f, .5f]);
        var clean = Build(null, [0f, .25f, .5f]);
        Assert.Equal(clean.Times.ToArray(), messy.Times.ToArray());
        Assert.Equal(3, messy.DistinctKeyCount);
        Assert.Equal(0, messy.OmittedKeyCount);
    }

    /// <summary>A clip without keys samples its duration as one span, or is the single instant 0 without one.</summary>
    [Fact]
    public void ClipWithoutKeysSamplesItsDurationOrZero()
    {
        var timed = Build(2f);
        Assert.Equal(SceneDenseSampleSchedule.StepsPerSpan + 1, timed.Count);
        Assert.Equal(0f, timed.Times[0]);
        Assert.Equal(2f, timed.Times[^1]);
        Assert.Equal(0, timed.DistinctKeyCount);

        var untimed = Build(null, []);
        Assert.Equal([0f], untimed.Times.ToArray());
        Assert.Equal(0f, untimed.EndSeconds);
        Assert.Equal(0, untimed.DistinctKeyCount);
    }

    /// <summary>One key ends the clip when no duration is given; a key at zero alone is the single instant 0.</summary>
    [Fact]
    public void ClipWithOneKeySpansFromZeroToIt()
    {
        var schedule = Build(null, [.5f]);
        Assert.Equal(SceneDenseSampleSchedule.StepsPerSpan + 1, schedule.Count);
        Assert.Equal(.5f, schedule.EndSeconds);
        Assert.Equal(.5f, schedule.Times[^1]);
        Assert.Equal(1, schedule.DistinctKeyCount);

        var zero = Build(null, [-0f]);
        Assert.Equal(1, zero.Count);
        Assert.Equal(0, BitConverter.SingleToInt32Bits(zero.Times[0]));
        Assert.Equal(1, zero.DistinctKeyCount);
    }

    /// <summary>Keys before 0 or after the authored duration are never played, so they are left out.</summary>
    [Fact]
    public void KeysOutsideTheClipAreLeftOut()
    {
        var schedule = Build(1f, [-.5f, .5f, 1.5f, 1.5f]);
        Assert.Equal(3, schedule.OmittedKeyCount);
        Assert.Equal(1, schedule.DistinctKeyCount);
        Assert.Equal(0f, schedule.Times[0]);
        Assert.Equal(1f, schedule.Times[^1]);
        Assert.All(schedule.Times.ToArray(), time => Assert.InRange(time, 0f, 1f));
        Assert.Equal(2 * SceneDenseSampleSchedule.StepsPerSpan + 1, schedule.Count);
    }

    /// <summary>The bound refuses too many input keys before copying, and too many times after the union.</summary>
    [Fact]
    public void SchedulesBeyondTheBoundAreRefused()
    {
        Assert.Equal(1 << 18, SceneDenseSampleSchedule.MaximumTimes);
        Assert.Equal(1 << 24, SceneDenseSampleSchedule.MaximumInputKeys);

        // 8,192 distinct keys need 8,192 + 8,191 x 31 = 262,113 times; one more key needs 262,145.
        var fits = Grid(8192);
        Assert.Equal(8192 + 8191 * 31, Build(null, fits).Count);
        Assert.Throws<NotSupportedException>(() => Build(null, Grid(8193)));

        // 2,049 channels sharing one 8,192-key array pass the raw-key bound by one channel; the channels are
        // references to one array, so the test allocates no more than the grid.
        var overRaw = Enumerable.Repeat(fits, SceneDenseSampleSchedule.MaximumInputKeys / 8192 + 1).ToArray();
        Assert.Throws<NotSupportedException>(() => Build(null, overRaw));
    }

    /// <summary>
    ///     Channels that share their keys are bounded by their union, not their raw count: 64 channels of the same
    ///     8,192-key grid are 524,288 raw keys, twice <see cref="SceneDenseSampleSchedule.MaximumTimes" />, but one
    ///     union of 8,192 keys that fits.
    /// </summary>
    [Fact]
    public void ManyChannelsSharingTheirKeysAreBoundedByTheirUnion()
    {
        var grid = Grid(8192);
        var shared = Enumerable.Repeat(grid, 64).ToArray();
        var schedule = Build(null, shared);
        Assert.Equal(Build(null, grid).Times.ToArray(), schedule.Times.ToArray());
        Assert.Equal(8192 + 8191 * 31, schedule.Count);
        Assert.Equal(8192, schedule.DistinctKeyCount);
    }

    /// <summary>Non-finite key times and durations are refused, and so is a negative duration.</summary>
    [Fact]
    public void NonFiniteInputIsRefused()
    {
        foreach (var invalid in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
        {
            Assert.Throws<ArgumentException>(() => Build(1f, [0f, invalid]));
            Assert.Throws<ArgumentException>(() => Build(invalid, [0f]));
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => Build(-1f, [0f]));
        Assert.Throws<ArgumentNullException>(() => new SceneDenseSampleSchedule(null!, 1f));
    }

    /// <summary>A duration of negative zero is the clip that ends at its start: one zero, stored as +0.</summary>
    [Fact]
    public void NegativeZeroDurationIsOneZero()
    {
        var schedule = Build(-0f, new[] { 0f }, new[] { -0f });
        Assert.Equal(1, schedule.Count);
        Assert.Equal(0, BitConverter.SingleToInt32Bits(schedule.Times[0]));
        Assert.Equal(0, BitConverter.SingleToInt32Bits(schedule.EndSeconds));
    }

    /// <summary>Builds a schedule from per-channel key times.</summary>
    private static SceneDenseSampleSchedule Build(float? duration, params float[][] channels)
    {
        return new SceneDenseSampleSchedule(channels, duration);
    }

    /// <summary>Distinct keys at exact multiples of 1/8 s.</summary>
    private static float[] Grid(int count)
    {
        var keys = new float[count];
        for (var index = 0; index < count; index++)
        {
            keys[index] = index / 8f;
        }

        return keys;
    }
}
