using Slfx77.Multitool.WinUI.Images;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Exposes committed checks while rejecting every mutation during a source notification.</summary>
internal sealed class CheckProbeTile : ThumbnailTile
{
    private bool _value;
    private bool _notifying;

    /// <summary>Counts all adapter setter calls, including unchanged requests.</summary>
    public int SetCalls { get; private set; }
    /// <summary>Simulates a source owner refusing an obsolete user request.</summary>
    public bool RejectChanges { get; set; }
    /// <summary>Shows export checks without requesting artwork.</summary>
    public override bool CanCheck => true;
    /// <summary>Uses the native fallback without a decoder.</summary>
    public override bool CanRequestThumbnail => false;
    /// <summary>Identifies the bounded fixture.</summary>
    public override string Caption => "Check feedback fixture";
    /// <summary>Does not add a provenance badge.</summary>
    public override string Badge => string.Empty;

    /// <summary>Forwards user requests while source publication rejects reentrant mutation.</summary>
    public override bool IsChecked
    {
        get => _value;
        set
        {
            SetCalls++;
            if (_notifying) throw new InvalidOperationException("Check binding echoed a source notification.");
            if (!RejectChanges) Publish(value);
        }
    }

    /// <summary>Publishes committed external selection without calling the user-request setter.</summary>
    /// <param name="value">The state selected by an independent tree or operation owner.</param>
    internal void Publish(bool value)
    {
        _value = value;
        _notifying = true;
        try { NotifyCheckStateChanged(); }
        finally { _notifying = false; }
    }
}
