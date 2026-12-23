// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.XamlTypeInfo;
using Slfx77.Multitool.WinUI.Shell;
using Xunit;

namespace Slfx77.Multitool.WinUI.HostTests;

/// <summary>Runs one check on a WinUI thread with the native control styles. A process can start one application.</summary>
internal sealed partial class HostApp : Application, IXamlMetadataProvider
{
    private readonly Func<Task> _check;
    private readonly XamlControlsXamlMetaDataProvider _types = new();
    private Task? _outcome;

    private HostApp(Func<Task> check)
    {
        _check = check;
    }

    /// <summary>Starts the application, runs the check and ends the application.</summary>
    /// <param name="check">The check, run on the application's thread.</param>
    /// <returns>A task with the check's outcome.</returns>
    /// <remarks>
    ///     The application's context must not outlast it: when a process ends, .NET waits on this thread for the pending
    ///     finalizers, and one that releases a control needs the thread's answer during that wait.
    /// </remarks>
    internal static Task RunAsync(Func<Task> check)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                WinRT.ComWrappersSupport.InitializeComWrappers();
                HostApp? app = null;
                WindowSynchronizationContext.Start(() => app = new HostApp(check));
                Assert.Null(SynchronizationContext.Current);
                var outcome = app?._outcome ??
                              throw new InvalidOperationException("The application ended before the check.");
                outcome.GetAwaiter().GetResult();
                done.TrySetResult();
            }
            catch (Exception failure)
            {
                done.TrySetException(failure);
            }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return done.Task;
    }

    /// <inheritdoc />
    public IXamlType GetXamlType(Type type) => _types.GetXamlType(type);

    /// <inheritdoc />
    public IXamlType GetXamlType(string fullName) => _types.GetXamlType(fullName);

    /// <inheritdoc />
    public XmlnsDefinition[] GetXmlnsDefinitions() => _types.GetXmlnsDefinitions();

    /// <inheritdoc />
    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            Resources.MergedDictionaries.Add(new XamlControlsResources());
            await _check();
            _outcome = Task.CompletedTask;
        }
        catch (Exception failure)
        {
            _outcome = Task.FromException(failure);
        }
        finally
        {
            Exit();
        }
    }
}
