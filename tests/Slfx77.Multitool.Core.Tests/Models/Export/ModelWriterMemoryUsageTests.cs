using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks that external writer observations preserve distinct measured and unavailable counters.</summary>
public sealed class ModelWriterMemoryUsageTests
{
    /// <summary>No missing process measurement is replaced by an unrelated job measurement.</summary>
    [Fact]
    public void UnknownProcessMeasurementsRemainUnknown()
    {
        var usage = new ModelWriterMemoryUsage(null, 2048, null, 4096);
        Assert.Null(usage.PeakPrivateBytes);
        Assert.Equal(2048, usage.PeakWorkingSetBytes);
        Assert.Null(usage.MinimumAvailableBytes);
        Assert.Equal(4096, usage.PeakJobBytes);
    }

    /// <summary>Invalid observations fail before a writer publishes a result.</summary>
    /// <param name="counter">The observation to make negative.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void NegativeMeasurementIsRejected(int counter)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ModelWriterMemoryUsage(
            counter == 0 ? -1 : null, counter == 1 ? -1 : null,
            counter == 2 ? -1 : null, counter == 3 ? -1 : null));
    }
}
