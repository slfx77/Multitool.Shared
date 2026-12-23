// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.WinUI.Worlds;

/// <summary>One scrolling page of the world viewer's side panel: its retained contents, in order, on the panel's inset.</summary>
/// <remarks>
///     Content made of <see cref="PanelSection" /> groups (a section, or a panel or user control whose first element is
///     one) stands on the page as it is, as the gallery's pages are made; any other content is set on the panel's inset
///     as one untitled group, made once for that content and kept until <see cref="Forget" />. The page arranges its
///     children again only when its contents change. A page that is not always offered collapses while it has nothing,
///     and the Maps page then drops its tab. Use on the UI thread.
/// </remarks>
internal sealed class WorldPanelPage
{
    private readonly bool _alwaysOffered;
    private readonly Dictionary<UIElement, PanelSection> _groups = new(ReferenceEqualityComparer.Instance);

    /// <summary>Creates an empty page.</summary>
    /// <param name="alwaysOffered">Whether the page keeps its tab while it has nothing to show.</param>
    internal WorldPanelPage(bool alwaysOffered)
    {
        _alwaysOffered = alwaysOffered;
        View.Visibility = alwaysOffered ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>The page, as the Maps page's side panel shows it.</summary>
    internal StackPanel View { get; } = new();

    /// <summary>Shows contents in order; null contents are left out.</summary>
    /// <param name="contents">The contents.</param>
    internal void Show(params UIElement?[] contents)
    {
        UIElement[] wanted = [.. contents.OfType<UIElement>()];
        View.Visibility = wanted.Length > 0 || _alwaysOffered ? Visibility.Visible : Visibility.Collapsed;
        if (wanted.Length == View.Children.Count && wanted.Select(Placed).SequenceEqual(View.Children))
        {
            return;
        }

        View.Children.Clear();
        foreach (var content in wanted)
        {
            View.Children.Add(Place(content));
        }
    }

    /// <summary>Lets go of the groups made for contents the page no longer shows, for example after another entry opened.</summary>
    internal void Forget()
    {
        foreach (var (content, group) in _groups.ToArray())
        {
            if (!View.Children.Contains(group))
            {
                group.Items.Remove(content);
                _groups.Remove(content);
            }
        }
    }

    /// <summary>The element that stands on the page for a content now, or null when its group is still to be made.</summary>
    private UIElement? Placed(UIElement content) => HasGroups(content) ? content : _groups.GetValueOrDefault(content);

    /// <summary>The element that stands on the page for a content, its untitled group made when it needs one.</summary>
    private UIElement Place(UIElement content)
    {
        if (HasGroups(content))
        {
            if (_groups.Remove(content, out var former))
            {
                former.Items.Remove(content);
            }

            return content;
        }

        if (!_groups.TryGetValue(content, out var group))
        {
            group = PanelSection.Untitled(content);
            _groups[content] = group;
        }

        return group;
    }

    /// <summary>Whether a content is made of panel groups, which bring the panel's inset with them.</summary>
    private static bool HasGroups(object? content) => content switch
    {
        PanelSection => true,
        UserControl control => HasGroups(control.Content),
        Panel { Children.Count: > 0 } panel => HasGroups(panel.Children[0]),
        _ => false
    };
}
