// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Worlds;
using Windows.System;

namespace Slfx77.Multitool.WinUI.Worlds;

/// <summary>Owns the world view selector's items, localized labels and user commits.</summary>
internal sealed class WorldViewModeChoice : IDisposable
{
    internal enum Choice
    {
        Map,
        Scene,
        Split,
        Cover,
        SplitCover
    }

    private readonly ComboBoxItem _map = Item("World.ViewMode.Map2D", Choice.Map);
    private readonly ComboBoxItem _scene = Item("World.ViewMode.Scene3D", Choice.Scene);
    private readonly ComboBoxItem _split = Item("World.ViewMode.Split", Choice.Split);
    private readonly ComboBoxItem _cover = Item("World.ViewMode.Cover", Choice.Cover);
    private readonly ComboBoxItem _splitCover = Item("World.ViewMode.SplitCover", Choice.SplitCover);
    private readonly Func<Choice, bool> _commit;
    private Action? _focusOnClose;
    private bool _committing;
    private bool _syncing;

    /// <summary>Creates the selector; <paramref name="commit" /> applies a user's choice and returns whether the host accepted it.</summary>
    internal WorldViewModeChoice(Func<Choice, bool> commit)
    {
        _commit = commit;
        AutomationProperties.SetAutomationId(Control, "World.ViewMode");
        Control.Items.Add(_map);
        Control.Items.Add(_scene);
        Control.Items.Add(_split);
        Control.SelectionChanged += OnSelectionChanged;
        Control.PreviewKeyDown += OnPreviewKeyDown;
        Control.DropDownClosed += OnDropDownClosed;
    }

    internal ComboBox Control { get; } = new()
    {
        MinWidth = 120, Visibility = Visibility.Collapsed,
        SelectionChangedTrigger = ComboBoxSelectionChangedTrigger.Committed
    };

    internal void SetStrings(IStringCatalog strings, WorldSceneCoverMode? mode)
    {
        AutomationProperties.SetName(Control, strings.GetString("World.ViewMode"));
        Caption(_map, strings.GetString("World.ViewMode.Map2D"));
        Caption(_scene, strings.GetString("World.ViewMode.Scene3D"));
        Caption(_split, strings.GetString("World.ViewMode.Split"));
        if (mode is not null)
        {
            var caption = mode.Caption();
            Caption(_cover, caption);
            Caption(_splitCover, strings.Format("World.ViewMode.SplitCover", caption));
        }
    }

    internal void Update(WorldViewerSession session, bool canPresent, bool offerCover, bool offerSplitCover)
    {
        var both = session.Entry is { HasMap2D: true, HasScene3D: true };
        var offerBoth = offerCover && offerSplitCover && both;
        var target = Target(session, offerCover, offerBoth);
        _syncing = true;
        try
        {
            _map.IsEnabled = session.Entry is { HasMap2D: true };
            _split.IsEnabled = both && canPresent;
            _splitCover.IsEnabled = _split.IsEnabled;
            // Add, select, then remove: the ComboBox refuses to remove its selected item (ArgumentException from
            // IVector.RemoveAt when an entry without a cover replaces one whose cover was chosen), so a choice
            // leaves the list only after the selection has moved off it.
            Add(_cover, offerCover);
            Add(_splitCover, offerBoth);
            Control.SelectedItem = target;
            Remove(_splitCover, offerBoth);
            Remove(_cover, offerCover);
            Control.Visibility = both || offerCover ? Visibility.Visible : Visibility.Collapsed;
        }
        finally
        {
            _syncing = false;
        }
    }

    internal void FocusAfterCommit(Action focus)
    {
        if (Control.IsDropDownOpen)
        {
            _focusOnClose = focus;
        }
        else if (_committing)
        {
            Control.DispatcherQueue.TryEnqueue(() => focus());
        }
        else
        {
            focus();
        }
    }

    public void Dispose()
    {
        _focusOnClose = null;
        Control.SelectionChanged -= OnSelectionChanged;
        Control.PreviewKeyDown -= OnPreviewKeyDown;
        Control.DropDownClosed -= OnDropDownClosed;
    }

    private static ComboBoxItem Item(string id, Choice choice)
    {
        var item = new ComboBoxItem { Tag = choice };
        AutomationProperties.SetAutomationId(item, id);
        return item;
    }

    private static void Caption(ComboBoxItem item, string text)
    {
        item.Content = text;
        AutomationProperties.SetName(item, text);
    }

    private void Add(ComboBoxItem item, bool present)
    {
        if (present && !Control.Items.Contains(item))
        {
            Control.Items.Add(item);
        }
    }

    private void Remove(ComboBoxItem item, bool present)
    {
        if (!present && Control.Items.Contains(item))
        {
            Control.Items.Remove(item);
        }
    }

    private ComboBoxItem Target(WorldViewerSession session, bool offerCover, bool offerBoth)
    {
        if (session.IsCoverShown && offerCover)
        {
            return session.IsSplitView && offerBoth ? _splitCover : _cover;
        }

        if (session.IsSplitView)
        {
            return _split;
        }

        return session.View == WorldCapabilities.Scene3D ? _scene : _map;
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs args)
    {
        if (!_syncing && Control.SelectedItem is ComboBoxItem { Tag: Choice choice })
        {
            _focusOnClose = null;
            _committing = true;
            try
            {
                if (!_commit(choice))
                {
                    // The host put the previous choice back. Keyboard focus may still sit on the refused choice's
                    // row of the closing list; return it to the selector once the list has closed, as Escape would.
                    FocusAfterCommit(() => Control.Focus(FocusState.Programmatic));
                }
            }
            finally
            {
                _committing = false;
            }
        }
    }

    private void OnPreviewKeyDown(object sender, KeyRoutedEventArgs args)
    {
        // A closed ComboBox normally commits each arrow immediately. Open its list for navigation before a cover
        // choice can move keyboard focus out of the selector. Escape then cancels the native tentative selection.
        if (!Control.IsDropDownOpen && Control.Items.Contains(_cover) &&
            args.Key is VirtualKey.Up or VirtualKey.Down or VirtualKey.Left or VirtualKey.Right)
        {
            Control.IsDropDownOpen = true;
            args.Handled = true;
        }
    }

    private void OnDropDownClosed(object? sender, object args)
    {
        var focus = _focusOnClose;
        _focusOnClose = null;
        if (focus is not null)
        {
            Control.DispatcherQueue.TryEnqueue(() => focus());
        }
    }
}
