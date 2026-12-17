// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Workflows;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks immutable display-message boundaries without replacing the actual localization implementation.</summary>
public sealed class WorkflowStatusMessageTests
{
    /// <summary>Raw status remains exact data, including an empty value and resource-like punctuation.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("Source.Error {0}: data1.cab")]
    public void RawTextIsNeverTreatedAsAResource(string text)
    {
        var message = WorkflowStatusMessage.Raw(text);
        Assert.Equal(text, message.Text);
        Assert.Null(message.ResourceKey);
        Assert.Empty(message.Arguments);
    }

    /// <summary>A keyed message captures its argument array while keeping its unformatted invariant resource identity.</summary>
    [Fact]
    public void ResourceArgumentsAreCopiedAndReadOnly()
    {
        object?[] arguments = [7, "native.mesh", null];
        var message = WorkflowStatusMessage.Resource("Models.Count", arguments);
        arguments[0] = 999;
        arguments[1] = "replacement.mesh";
        Assert.Null(message.Text);
        Assert.Equal("Models.Count", message.ResourceKey);
        Assert.Equal(7, message.Arguments[0]);
        Assert.Equal("native.mesh", message.Arguments[1]);
        Assert.Null(message.Arguments[2]);
        Assert.Throws<NotSupportedException>(() => ((IList<object?>)message.Arguments)[0] = 10);
    }

    /// <summary>The reporter copies argument values before a delayed dispatcher can observe caller-array changes.</summary>
    [Fact]
    public void ReporterCapturesArgumentsBeforeQueuedPublication()
    {
        var host = new WorkflowStatusTestHost();
        object?[] arguments = [3, "bank.sbv"];
        var reporter =
            host.Controller.CreateReporter("Audio", static () => true, TestContext.Current.CancellationToken);
        host.Controller.SetActivePane("Audio");
        reporter.SetStatusResource("Audio.Catalog", arguments);
        arguments[0] = 100;
        host.Drain();
        Assert.Equal("Audio.Catalog", host.Last!.ResourceKey);
        Assert.Equal(3, host.Last.Arguments[0]);
    }

    /// <summary>Invalid message inputs fail before they can become deferred UI work.</summary>
    [Fact]
    public void InvalidMessageInputsAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => WorkflowStatusMessage.Raw(null!));
        Assert.Throws<ArgumentNullException>(() => WorkflowStatusMessage.Resource(null!));
        Assert.Throws<ArgumentException>(() => WorkflowStatusMessage.Resource(" "));
        Assert.Throws<ArgumentNullException>(() => WorkflowStatusMessage.Resource("Key", null!));
        var host = new WorkflowStatusTestHost();
        var reporter =
            host.Controller.CreateReporter("Models", static () => true, TestContext.Current.CancellationToken);
        Assert.Throws<ArgumentNullException>(() => reporter.SetMessage(null!));
        host.Drain();
        Assert.Empty(host.Published);
    }
}
