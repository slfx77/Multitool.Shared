// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Operations;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Operations;

/// <summary>Checks recoverable item outcomes without introducing another execution or input-lifetime owner.</summary>
public sealed class RecoverableOperationTests
{
    /// <summary>Factories distinguish normal null/false returns from failures and reject an absent failure.</summary>
    [Fact]
    public void FactoriesPreserveValueMeaningAndFailureIdentity()
    {
        var empty = OperationAttempt<object?>.Succeeded(null);
        Assert.True(empty.IsSuccess);
        Assert.Null(empty.Value);
        Assert.Null(empty.Failure);
        var skipped = OperationAttempt<bool>.Succeeded(false);
        Assert.True(skipped.IsSuccess);
        Assert.False(skipped.Value);
        var failure = new IOException("source failed");
        var failed = OperationAttempt<object>.Failed(failure);
        Assert.False(failed.IsSuccess);
        Assert.Null(failed.Value);
        Assert.Same(failure, failed.Failure);
        Assert.False(OperationAttempt<bool>.Failed(failure).Value);
        Assert.Throws<ArgumentNullException>(() => OperationAttempt<object>.Failed(null!));
    }

    /// <summary>Successful calls forward the exact request and token while retaining their result reference.</summary>
    /// <returns>Completion after the handler and result identities are checked.</returns>
    [Fact]
    public async Task SuccessPreservesRequestTokenAndResult()
    {
        var request = new object();
        var value = new object();
        var token = TestContext.Current.CancellationToken;
        var calls = 0;
        var handler = new SequentialTestOperation<object, object>((input, receivedToken) =>
        {
            calls++;
            Assert.Same(request, input);
            Assert.Equal(token, receivedToken);
            return Task.FromResult(value);
        });
        var operation = new RecoverableOperation<object, object>(handler,
            _ => throw new InvalidOperationException("Policy is not a success observer."));

        var result = await operation.ExecuteAsync(request, token);

        Assert.Equal(1, calls);
        Assert.True(result.IsSuccess);
        Assert.Same(value, result.Value);
        Assert.Null(result.Failure);
        Assert.Throws<ArgumentNullException>(() => new RecoverableOperation<object, object>(null!, _ => true));
        Assert.Throws<ArgumentNullException>(() => new RecoverableOperation<object, object>(handler, null!));
    }

    /// <summary>
    ///     Accepted synchronous throws and faulted tasks retain the original exception without inventing a successful
    ///     value.
    /// </summary>
    /// <returns>Completion after both handler failure paths are checked.</returns>
    [Fact]
    public async Task AcceptedFailuresPreserveOriginalExceptions()
    {
        foreach (var synchronous in new[] { false, true })
        {
            var failure = new IOException("expected source failure");
            var handler = new SequentialTestOperation<int, object>((_, _) =>
                synchronous ? throw failure : Task.FromException<object>(failure));
            var operation = new RecoverableOperation<int, object>(handler, error =>
            {
                Assert.Same(failure, error);
                return true;
            });

            var result = await operation.ExecuteAsync(7, TestContext.Current.CancellationToken);

            Assert.False(result.IsSuccess);
            Assert.Null(result.Value);
            Assert.Same(failure, result.Failure);
        }
    }

    /// <summary>Pre-cancellation stops before either borrowed handler or failure policy can run.</summary>
    /// <returns>Completion after token identity and untouched call counts are checked.</returns>
    [Fact]
    public async Task PreCancellationDoesNotInvokeHandlerOrPolicy()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await cancellation.CancelAsync();
        var calls = 0;
        var policies = 0;
        var operation = new RecoverableOperation<int, bool>(new SequentialTestOperation<int, bool>((_, _) =>
        {
            calls++;
            return Task.FromResult(true);
        }), _ =>
        {
            policies++;
            return true;
        });

        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            operation.ExecuteAsync(0, cancellation.Token));

        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(0, calls);
        Assert.Equal(0, policies);
    }

    /// <summary>Cancellation exceptions bypass recovery even when the token is foreign or has not been canceled.</summary>
    /// <returns>Completion after both original cancellation exceptions propagate unchanged.</returns>
    [Fact]
    public async Task CancellationNeverBecomesAnItemFailure()
    {
        foreach (var canceled in new[] { false, true })
        {
            using var foreign = new CancellationTokenSource();
            if (canceled)
            {
                await foreign.CancelAsync();
            }

            var failure = new OperationCanceledException("foreign operation canceled", foreign.Token);
            var policies = 0;
            var operation = new RecoverableOperation<int, bool>(new SequentialTestOperation<int, bool>((_, _) =>
                Task.FromException<bool>(failure)), _ =>
            {
                policies++;
                return true;
            });

            var propagated = await Assert.ThrowsAsync<OperationCanceledException>(() =>
                operation.ExecuteAsync(0, TestContext.Current.CancellationToken));

            Assert.Same(failure, propagated);
            Assert.Equal(0, policies);
        }
    }

    /// <summary>Unaccepted operation errors and predicate errors stop execution with their original exception identity.</summary>
    /// <returns>Completion after both unexpected paths are checked.</returns>
    [Fact]
    public async Task UnexpectedAndPredicateFailuresPropagate()
    {
        var failure = new InvalidDataException("unaccepted input");
        var policyFailure = new InvalidOperationException("policy failed");
        var handler = new SequentialTestOperation<int, bool>((_, _) => Task.FromException<bool>(failure));
        var unaccepted = new RecoverableOperation<int, bool>(handler, _ => false);
        var brokenPolicy = new RecoverableOperation<int, bool>(handler, error =>
        {
            Assert.Same(failure, error);
            throw policyFailure;
        });

        Assert.Same(failure, await Assert.ThrowsAsync<InvalidDataException>(() =>
            unaccepted.ExecuteAsync(0, TestContext.Current.CancellationToken)));
        Assert.Same(policyFailure, await Assert.ThrowsAsync<InvalidOperationException>(() =>
            brokenPolicy.ExecuteAsync(0, TestContext.Current.CancellationToken)));
    }

    /// <summary>
    ///     A confirmed return after cancellation remains in existing job accounting and prevents the next item from
    ///     starting.
    /// </summary>
    /// <returns>Completion after cancellation outcome, retained value and exact owner retirement are checked.</returns>
    [Fact]
    public async Task SuccessfulReturnAfterCancellationRemainsCounted()
    {
        var value = new object();
        var calls = 0;
        var owner = new TestOwnedResource();
        OwnedSequentialJob<int, OperationAttempt<object>>? job = null;
        var handler = new SequentialTestOperation<int, object>((_, _) =>
        {
            calls++;
            job!.Cancel();
            return Task.FromResult(value);
        });
        await using var owned = new OwnedSequentialJob<int, OperationAttempt<object>>(
            new RecoverableOperation<int, object>(handler, _ => true));
        job = owned;

        var result = await owned.RunAsync(new SequentialOperationRequest<int, OperationAttempt<object>>([1, 2]),
            owner, TestContext.Current.CancellationToken);

        Assert.Equal(OperationJobOutcome.Canceled, result.Outcome);
        Assert.Null(result.ExecutionFailure);
        var confirmed = Assert.Single(result.Results).Result;
        Assert.True(confirmed.IsSuccess);
        Assert.Same(value, confirmed.Value);
        Assert.Equal(1, calls);
        Assert.Equal(1, owner.DisposeCount);
        var text = OperationAttemptText.Terminal(result, 2, _ => true, input => "source{" + input + "}");
        Assert.Equal("Canceled after exporting 1 of 2 item(s).",
            text.Resolve(SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"))));
    }

    /// <summary>The existing sequential job retains success/failure/success in order and retires its sole input owner once.</summary>
    /// <returns>Completion after all outcomes and final source retirement are checked.</returns>
    [Fact]
    public async Task JobContinuesAfterRecoverableFailureAndRetiresOwner()
    {
        var failure = new IOException("second input failed");
        var owner = new TestOwnedResource();
        var calls = new List<int>();
        var handler = new SequentialTestOperation<int, int>((input, _) =>
        {
            Assert.Equal(0, owner.DisposeCount);
            calls.Add(input);
            return input == 2 ? Task.FromException<int>(failure) : Task.FromResult(input * 10);
        });
        await using var job = new OwnedSequentialJob<int, OperationAttempt<int>>(
            new RecoverableOperation<int, int>(handler, error => error is IOException));

        var result = await job.RunAsync(new SequentialOperationRequest<int, OperationAttempt<int>>([1, 2, 3]),
            owner, TestContext.Current.CancellationToken);

        Assert.Equal(OperationJobOutcome.Completed, result.Outcome);
        Assert.Null(result.ExecutionFailure);
        int[] expectedOrder = [1, 2, 3];
        bool[] expectedSuccess = [true, false, true];
        Assert.Equal(expectedOrder, calls);
        Assert.Equal(expectedOrder, result.Results.Select(item => item.Input));
        Assert.Equal(expectedSuccess, result.Results.Select(item => item.Result.IsSuccess));
        Assert.Equal(10, result.Results[0].Result.Value);
        Assert.Same(failure, result.Results[1].Result.Failure);
        Assert.Equal(0, result.Results[1].Result.Value);
        Assert.Equal(30, result.Results[2].Result.Value);
        Assert.Equal(1, owner.DisposeCount);
        Assert.False(job.IsRunning);
    }

    /// <summary>
    ///     Terminal text counts successful false results as skips and preserves every failure's raw identity and message
    ///     order.
    /// </summary>
    /// <returns>Completion after English and pseudo-localized messages resolve from the same retained outcome.</returns>
    [Fact]
    public async Task TerminalTextRetainsFailuresWithoutCountingSkippedWrites()
    {
        var first = new IOException("cannot open {source}");
        var second = new InvalidDataException("bad field {1}");
        var handler = new SequentialTestOperation<string, bool>((input, _) => input switch
        {
            "first{0}.bin" => Task.FromException<bool>(first),
            "second{1}.bin" => Task.FromException<bool>(second),
            "skip.bin" => Task.FromResult(false),
            _ => Task.FromResult(true)
        });
        await using var job = new OwnedSequentialJob<string, OperationAttempt<bool>>(
            new RecoverableOperation<string, bool>(handler, _ => true));
        var result = await job.RunAsync(new SequentialOperationRequest<string, OperationAttempt<bool>>(
                ["written.bin", "first{0}.bin", "skip.bin", "second{1}.bin", "last.bin"]),
            cancellationToken: TestContext.Current.CancellationToken);

        var text = OperationAttemptText.Terminal(result, 5, written => written, input => input);
        var english = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"));
        var expectedFailures = "first{0}.bin: cannot open {source}" + Environment.NewLine +
                               "second{1}.bin: bad field {1}";
        Assert.Equal("Exported 2 of 5 item(s).\nFailed items: 2\n" + expectedFailures, text.Resolve(english));
        Assert.True(result.Results[2].Result.IsSuccess);
        Assert.False(result.Results[2].Result.Value);
        var pseudo = text.Resolve(SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"), true));
        Assert.Contains(expectedFailures, pseudo);
        Assert.Contains("Exported 2 of 5 item(s).", pseudo);
        Assert.DoesNotContain("skip.bin", pseudo);
        Assert.NotEqual(text.Resolve(english), pseudo);
    }
}
