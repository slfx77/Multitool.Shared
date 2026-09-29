using System.ComponentModel;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Provides synthetic table properties and observable subscription ownership without native controls.</summary>
internal class SortedTableTestRow : INotifyPropertyChanged
{
    private PropertyChangedEventHandler? _changed;

    /// <summary>Creates a row with an independent object identity and display name.</summary>
    /// <param name="name">The synthetic display name.</param>
    public SortedTableTestRow(string name)
    {
        Name = name;
    }

    /// <summary>Gets the current natural-sort label.</summary>
    public string Name { get; private set; }

    /// <summary>Gets an optional formatted display value for byte-size and duration sorting.</summary>
    public string? Display { get; init; }

    /// <summary>Gets an optional nested row for public-property path resolution.</summary>
    public SortedTableTestRow? Child { get; init; }

    /// <summary>Gets the current number of property-change subscriptions.</summary>
    public int ObserverCount { get; private set; }

    /// <summary>Registers property-change observers while exposing their ownership to lifecycle tests.</summary>
    public event PropertyChangedEventHandler? PropertyChanged
    {
        add
        {
            _changed += value;
            ObserverCount++;
        }
        remove
        {
            _changed -= value;
            ObserverCount--;
        }
    }

    /// <summary>Changes the name and raises the notification consumed by the actual projection.</summary>
    /// <param name="name">The replacement synthetic name.</param>
    public void Rename(string name)
    {
        Name = name;
        _changed?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
    }
}
