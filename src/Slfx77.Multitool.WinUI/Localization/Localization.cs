using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Localization;
using WinRT;

namespace Slfx77.Multitool.WinUI.Localization;

/// <summary>Associates a window-owned display controller with a retained visual subtree.</summary>
/// <remarks>Use on the UI thread. Deferred state belongs to individual targets and never discovers a global window.</remarks>
[GeneratedWinRTExposedType]
public sealed class Localization : DependencyObject
{
    private static readonly DependencyProperty PendingBindingsProperty = DependencyProperty.RegisterAttached(
        "PendingBindings", typeof(object), typeof(Localization), new PropertyMetadata(null));

    /// <summary>The explicit owner inherited by lookup through visual ancestors.</summary>
    public static readonly DependencyProperty ContextProperty = DependencyProperty.RegisterAttached(
        "Context", typeof(object), typeof(Localization), new PropertyMetadata(null));

    /// <summary>Assigns the owner and resolves this target's pending declarations without traversing its subtree.</summary>
    /// <param name="target">The root or detached control that belongs to this window.</param>
    /// <param name="value">The window-owned controller, or null to clear the explicit association.</param>
    /// <remarks>
    ///     Call on the UI thread. Descendants resolve their own pending declarations when loaded;
    ///     detached targets without visual ancestry require their own explicit context.
    /// </remarks>
    public static void SetContext(DependencyObject target, LocalizationController? value)
    {
        AssignContext(target, value);
        ApplyPending(target);
    }

    /// <summary>Finds an explicit owner on this object or its nearest visual ancestor.</summary>
    /// <param name="target">An existing visual; detached flyouts require an explicit owner.</param>
    /// <returns>The associated controller, or null before the visual is mounted.</returns>
    public static LocalizationController? GetContext(DependencyObject target)
    {
        ArgumentNullException.ThrowIfNull(target);
        for (var current = target; current is not null;)
        {
            if (current.GetValue(ContextProperty) is LocalizationController context)
            {
                return context;
            }

            if (current is not UIElement)
            {
                return null;
            }

            current = VisualTreeHelper.GetParent(current);
        }

        return null;
    }

    /// <summary>Binds immediately or retains one declaration until this target acquires its window owner.</summary>
    /// <param name="target">The existing target, which need not have been attached to a visual parent yet.</param>
    /// <param name="property">The display property whose previous pending declaration is replaced.</param>
    /// <param name="key">The invariant resource key.</param>
    /// <param name="arguments">Values copied now; only explicit ResourceArgument values are translated.</param>
    /// <remarks>
    ///     Use on the UI thread. An unowned FrameworkElement retries on Loaded; other detached objects
    ///     require SetContext. Pending state belongs to the target, holds no controller and does not render.
    ///     A later binding or SetRaw supersedes this declaration before it can be applied.
    /// </remarks>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    /// <exception cref="ArgumentException">The resource key is blank.</exception>
    public static void Bind(DependencyObject target, DependencyProperty property, string key,
        params object?[] arguments)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(property);
        var render = LocalizationController.CreateResourceRenderer(key, arguments);
        BindRenderer(target, property, render);
    }

    /// <summary>Binds a shared catalog key through the target's existing window owner, including deferred mounting.</summary>
    /// <param name="target">The retained target; an unowned FrameworkElement waits for its existing Loaded registration.</param>
    /// <param name="property">The display property owned by this binding.</param>
    /// <param name="key">The nonblank invariant key in the shared catalog.</param>
    /// <remarks>
    ///     No display controller is created. The formatter retains its target weakly and uses the owner assigned before
    ///     rendering.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The target, property or key is null.</exception>
    /// <exception cref="ArgumentException">The shared key is blank.</exception>
    public static void BindShared(DependencyObject target, DependencyProperty property, string key)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(property);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        var weakTarget = new WeakReference<DependencyObject>(target);
        BindRenderer(target, property, catalog =>
        {
            if (!weakTarget.TryGetTarget(out var current) || GetContext(current) is not { } owner)
            {
                throw new InvalidOperationException(
                    "Shared display text requires its target's existing window localization owner.");
            }

            return SharedStrings.Create(catalog.Culture, owner.Language.IsPseudoLocalized).GetString(key);
        });
    }

    /// <summary>Uses the existing immediate or pending registration without introducing a second localization lifetime.</summary>
    /// <param name="target">The validated display target.</param>
    /// <param name="property">The validated display property.</param>
    /// <param name="render">The formatter, which runs only after a window controller assigns this target's owner.</param>
    private static void BindRenderer(DependencyObject target, DependencyProperty property,
        Func<IStringCatalog, string> render)
    {
        if (GetContext(target) is { } owner)
        {
            owner.Bind(target, property, render);
            return;
        }

        var pending = target.GetValue(PendingBindingsProperty) as PendingLocalizationBindings;
        if (pending is null)
        {
            pending = new PendingLocalizationBindings(target);
            target.SetValue(PendingBindingsProperty, pending);
        }

        pending.Set(property, render);
    }

    /// <summary>Registers authored Property=Resource declarations with immediate or deferred ownership.</summary>
    /// <param name="target">The existing display target.</param>
    /// <param name="declarations">Semicolon-separated mappings using the controller's existing property vocabulary.</param>
    /// <exception cref="ArgumentNullException">The target or declaration text is null.</exception>
    /// <exception cref="ArgumentException">A declaration or display property is unsupported.</exception>
    public static void BindKeys(DependencyObject target, string declarations)
    {
        LocalizationController.VisitKeyDeclarations(target, declarations,
            (property, key) => Bind(target, property, key));
    }

    /// <summary>Publishes raw data and cancels pending or active localization, including an equal raw value.</summary>
    /// <param name="target">The existing target, whether mounted or still awaiting an owner.</param>
    /// <param name="property">The property returned to its raw data producer.</param>
    /// <param name="value">The exact untranslated source value.</param>
    /// <remarks>No controller is created and no source value is retained by the deferred registration mechanism.</remarks>
    /// <exception cref="ArgumentNullException">The target or property is null.</exception>
    public static void SetRaw(DependencyObject target, DependencyProperty property, object? value)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(property);
        ClearPending(target, property);
        if (GetContext(target) is { } owner)
        {
            owner.SetRaw(target, property, value);
        }
        else
        {
            target.SetValue(property, value);
        }
    }

    /// <summary>Assigns a controller before its direct binding without recursively applying other declarations.</summary>
    /// <param name="target">The existing binding target.</param>
    /// <param name="value">Its explicit owner, or null to restore ancestor lookup.</param>
    internal static void AssignContext(DependencyObject target, LocalizationController? value)
    {
        ArgumentNullException.ThrowIfNull(target);
        target.SetValue(ContextProperty, value);
    }

    /// <summary>Retires a pending declaration before a newer direct binding or raw assignment can publish.</summary>
    /// <param name="target">The target whose pending registration is superseded.</param>
    /// <param name="property">The one property to cancel.</param>
    internal static void ClearPending(DependencyObject target, DependencyProperty property)
    {
        (target.GetValue(PendingBindingsProperty) as PendingLocalizationBindings)?.Remove(property);
    }

    /// <summary>Attempts this target's remaining registrations through its existing controller.</summary>
    /// <param name="target">The target with a newly assigned or discovered owner.</param>
    internal static void ApplyPending(DependencyObject target)
    {
        (target.GetValue(PendingBindingsProperty) as PendingLocalizationBindings)?.Apply();
    }

    /// <summary>Releases only the completed state instance, without disturbing a reentrant replacement.</summary>
    /// <param name="target">The target that retained pending state.</param>
    /// <param name="pending">The now-empty state requesting release.</param>
    internal static void ReleasePending(DependencyObject target, PendingLocalizationBindings pending)
    {
        if (ReferenceEquals(target.GetValue(PendingBindingsProperty), pending))
        {
            target.ClearValue(PendingBindingsProperty);
        }
    }
}
