using System.Reflection;
using System.Runtime.CompilerServices;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Reads one exact held Clear/ObserveBackground task pair without advancing or modifying either state machine.</summary>
/// <remarks>This is a bounded development dependency on the deployed .NET continuation shape, not a
/// general task graph inspector. An absent or ambiguous shape is an explicit unexercised gate failure.</remarks>
internal static class SceneViewProbeBackground
{
    /// <summary>Finds the actual background observer registered on the sole held automatic Clear operation.</summary>
    /// <param name="view">Exact controller owner after automatic cancellation has cleared its current source.</param>
    /// <param name="requestIdentity">Exact old source identity captured before cancellation.</param>
    /// <returns>The actual pending public operation and its existing registered observer task.</returns>
    internal static (Task Clear, Task Observer) Capture(NativeSceneView view, long requestIdentity)
    {
        var controller = SceneBufferProbeReadback.Field<NativeSceneController>(view, "_controller");
        var operations = SceneBufferProbeReadback.Field<HashSet<Task>>(controller, "_operations");
        if (view.Snapshot.RequestIdentity != 0 || operations.Count != 1)
            throw new InvalidOperationException("Expected exactly one held automatic Clear after current-source cancellation.");
        var clear = operations.Single();
        if (clear.IsCompleted) throw new InvalidOperationException("The actual source drain is not held.");
        var continuation = Read(clear, "m_continuationObject");
        Task observer;
        if (continuation is Task direct)
        {
            observer = direct;
        }
        else if (continuation.GetType().Assembly == typeof(Task).Assembly &&
            continuation.GetType().FullName == "System.Threading.Tasks.SynchronizationContextAwaitTaskContinuation" &&
            Read(continuation, "m_action") is Action action && action.GetInvocationList().Length == 1 && action.Target is Task captured)
        {
            observer = captured;
        }
        else throw new InvalidOperationException("The deployed runtime has no single recognized actual Clear observer continuation.");
        var state = Read(observer, "StateMachine");
        var stateType = state.GetType();
        var method = typeof(NativeSceneController).GetMethod("ObserveBackgroundAsync", BindingFlags.Instance | BindingFlags.NonPublic);
        var expectedStateType = method?.GetCustomAttribute<AsyncStateMachineAttribute>()?.StateMachineType;
        if (expectedStateType is null || stateType != expectedStateType || observer.IsCompleted || ReferenceEquals(clear, observer) ||
            !ReferenceEquals(Read(state, "<>4__this"), controller) || !ReferenceEquals(Read(state, "operation"), clear) ||
            Read(state, "requestIdentity") is not long identity || identity != requestIdentity)
            throw new InvalidOperationException("The registered observer does not bind the exact controller, Clear task and canceled request.");
        return (clear, observer);
    }

    /// <summary>Reads one named instance field from its declared type or base types without invoking code.</summary>
    /// <param name="owner">Exact observed runtime object.</param>
    /// <param name="name">Single explicitly inventoried field name.</param>
    /// <returns>The existing non-null field value; no owner state is written.</returns>
    private static object Read(object owner, string name)
    {
        for (Type? type = owner.GetType(); type is not null; type = type.BaseType)
        {
            var field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (field is not null) return field.GetValue(owner) ?? throw new InvalidOperationException("Null actual task field: " + name);
        }
        throw new InvalidOperationException("Unrecognized actual task field: " + name);
    }
}
