using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace EasyDownload.Controls;

/// <summary>
/// A TextBlock that reliably exposes itself as a UIA live region so NVDA/Narrator read
/// status changes immediately without the user having to move focus.
/// </summary>
public sealed class LiveTextBlock : TextBlock
{
    public static readonly DependencyProperty LiveSettingProperty = DependencyProperty.Register(
        nameof(LiveSetting), typeof(AutomationLiveSetting), typeof(LiveTextBlock),
        new PropertyMetadata(AutomationLiveSetting.Polite));

    public AutomationLiveSetting LiveSetting
    {
        get => (AutomationLiveSetting)GetValue(LiveSettingProperty);
        set => SetValue(LiveSettingProperty, value);
    }

    /// <summary>Updates the visible text/name and raises the UIA live-region event.</summary>
    public void Announce(string message)
    {
        Text = message;
        AutomationProperties.SetName(this, message);
        RaiseLiveRegionChanged();
    }

    /// <summary>Updates the visible text/name without forcing a spoken interruption.</summary>
    public void SetSilently(string message)
    {
        if (!string.Equals(Text, message, StringComparison.Ordinal))
            Text = message;
        AutomationProperties.SetName(this, message);
    }

    public void RaiseLiveRegionChanged()
    {
        try
        {
            var peer = UIElementAutomationPeer.FromElement(this) ?? UIElementAutomationPeer.CreatePeerForElement(this);
            peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }
        catch
        {
            // Accessibility notifications must never crash the app.
        }
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new LiveTextBlockAutomationPeer(this);

    private sealed class LiveTextBlockAutomationPeer : TextBlockAutomationPeer
    {
        private readonly LiveTextBlock _owner;

        public LiveTextBlockAutomationPeer(LiveTextBlock owner) : base(owner) => _owner = owner;

        protected override AutomationLiveSetting GetLiveSettingCore() => _owner.LiveSetting;

        protected override string GetNameCore()
        {
            var name = base.GetNameCore();
            if (!string.IsNullOrWhiteSpace(name)) return name;
            return _owner.Text ?? "";
        }
    }
}
