using System.ComponentModel;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exposes a replaceable nested property and exact root notifications without changing existing table fixtures.</summary>
internal sealed class SortedTablePathTestRow : INotifyPropertyChanged
{
    /// <summary>Creates a parent with the supplied nested reference.</summary>
    /// <param name="child">The current child value, or null.</param>
    public SortedTablePathTestRow(SortedTableTestRow? child)
    {
        Child = child;
    }

    /// <summary>The public property resolved by the actual normalized path helper.</summary>
    public SortedTableTestRow? Child { get; private set; }

    /// <summary>Notifies the sortable view about authored parent changes.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Replaces a child and publishes the ordinary unpadded root property name.</summary>
    /// <param name="child">The replacement reference, or null.</param>
    public void ReplaceChild(SortedTableTestRow? child)
    {
        Child = child;
        Notify(nameof(Child));
    }

    /// <summary>Publishes a specific or all-properties notification for scheduler boundary checks.</summary>
    /// <param name="propertyName">The property name, or null to indicate all properties.</param>
    public void Notify(string? propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
