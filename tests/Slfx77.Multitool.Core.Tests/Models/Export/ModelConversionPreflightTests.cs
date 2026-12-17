using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Sources;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

public sealed class ModelConversionPreflightTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OnlyTheSmallerReadBudgetMayRetryWithAFreshLifetime(bool budgetExceeded)
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new OriginalExportTestDirectory();
        await using var source = new ModelOutputTestSource();
        var input = ModelInputItem.File(source.Add("body.nif"), Path.Combine(directory.Root, "body.nif"));
        var events = new List<string>();
        var preflight = new SmallEstimate();
        ModelReadContext? retryContext = null;
        var reader = new ModelConversionTestReader();
        reader.OnRead = (item, context, cancellationToken) =>
        {
            if (!ReferenceEquals(preflight.Cache, context.CacheScope))
            {
                Assert.Equal(1, preflight.Cache!.DisposeCalls);
                Assert.Same(retryContext, context);
                return ModelConversionTestReader.ReadModel(item, context, cancellationToken);
            }
            if (budgetExceeded)
                throw new ModelConversionMemoryBudgetException("The smaller estimate was exceeded.", new NotSupportedException(),
                    fresh => retryContext = fresh);
            throw new InvalidDataException("The selected input cannot be decoded.");
        };
        var writers = new ModelWriterRegistry([new ModelWriterContractTestWriter()]);
        var gate = new ModelMemoryGate(static () => new ModelMemorySample(16L << 30));
        var operation = new ModelConvertOperation(new ModelOutputPlanner(new ModelSourceRegistry([reader]), writers), writers, gate);
        var full = new ModelMemoryEstimate(input.Source.Length!.Value, 4L << 30, "Ordinary reservation.");
        var request = new ModelConvertRequest(new ModelOutputRequest([input], directory.Output),
            _ => new ModelConversionTestCache("body", events), _ => full) { MemoryPreflight = preflight };

        var result = Assert.Single((await operation.ExecuteAsync(request, token)).Items);

        Assert.Equal(1, preflight.Calls);
        Assert.Equal(budgetExceeded ? 2 : 1, reader.Reads.Count);
        Assert.Equal(budgetExceeded ? ModelItemOutcome.Skipped : ModelItemOutcome.Failed, result.Outcome);
        Assert.Equal(budgetExceeded ? full.RequiredAvailableBytes : ModelMemoryEstimate.MinimumAvailableBytes,
            result.Memory!.Estimate.RequiredAvailableBytes);
        Assert.Null(result.UnretiredInput);
        Assert.Null(result.UnretiredCache);
        Assert.Equal(source.Opened.Count, source.StreamDisposals);
    }

    private sealed class SmallEstimate : IModelConversionMemoryPreflight
    {
        internal int Calls { get; private set; }
        internal ModelConversionTestCache? Cache { get; private set; }
        public bool Applies(ModelOutputItem item, IReadOnlyDictionary<string, string> readerOptions) => true;

        public ValueTask<ModelMemoryEstimate> PrepareAsync(ModelReadContext context, ModelMemoryEstimate conservative,
            CancellationToken cancellationToken)
        {
            Calls++;
            Cache = Assert.IsType<ModelConversionTestCache>(context.CacheScope);
            return ValueTask.FromResult(new ModelMemoryEstimate(conservative.SourceBytes, 0, "Bounded fixture."));
        }
    }

    [Fact]
    public async Task RefusedConservativeRetryPreservesObservedStage()
    {
        var token = TestContext.Current.CancellationToken;
        using var directory = new OriginalExportTestDirectory();
        await using var source = new ModelOutputTestSource();
        var input = ModelInputItem.File(source.Add("body.nif"), Path.Combine(directory.Root, "body.nif"));
        Directory.CreateDirectory(directory.Output);
        var stage = Path.Combine(directory.Output, ".body.glb.0123456789abcdef0123456789abcdef.tmp");
        await File.WriteAllTextAsync(stage, "prior stage", token);
        var reader = new ModelConversionTestReader
        {
            OnRead = (_, _, _) => throw new ModelConversionMemoryBudgetException("Retry.", new NotSupportedException(),
                _ => throw new InvalidOperationException("Admission should refuse before retry preparation."))
        };
        var writers = new ModelWriterRegistry([new ModelWriterContractTestWriter()]);
        var gate = new ModelMemoryGate(static () => new ModelMemorySample(5L << 30), new ExpiredClock());
        var operation = new ModelConvertOperation(new ModelOutputPlanner(new ModelSourceRegistry([reader]), writers), writers, gate);
        var request = new ModelConvertRequest(new ModelOutputRequest([input], directory.Output,
                new ModelConvertOptions(overwrite: true)), _ => new ModelConversionTestCache("body", []),
            _ => new ModelMemoryEstimate(4, 4L << 30, "Ordinary reservation.")) { MemoryPreflight = new SmallEstimate() };

        var result = Assert.Single((await operation.ExecuteAsync(request, token)).Items);
        Assert.Equal(ModelItemOutcome.NotAttempted, result.Outcome);
        Assert.Equal("prior stage", await File.ReadAllTextAsync(stage, token));
        Assert.Single(reader.Reads);
        Assert.Equal(source.Opened.Count, source.StreamDisposals);
    }

    private sealed class ExpiredClock : TimeProvider
    {
        private long _ticks;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => Interlocked.Add(ref _ticks, TimeSpan.TicksPerMinute);
    }
}
