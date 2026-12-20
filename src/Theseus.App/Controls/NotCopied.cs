using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Theseus.App.Services;

namespace Theseus.App.Controls;

internal sealed class NotCopied(FrameworkElement by)
{
    internal static readonly DependencyProperty OpenTipProperty = DependencyProperty.RegisterAttached(
        "OpenTip", typeof(ToolTip), typeof(NotCopied), new PropertyMetadata(null));

    private static readonly TimeSpan ShownFor = TimeSpan.FromSeconds(5);

    public void Say()
    {
        if (by.GetValue(OpenTipProperty) is ToolTip earlier)
        {
            earlier.IsOpen = false;
        }

        ToolTip tip = new() { Content = ClipboardText.CouldNot, PlacementTarget = by, Placement = PlacementMode.Bottom, StaysOpen = false };
        DispatcherTimer shown = new() { Interval = ShownFor };
        shown.Tick += (_, _) => Close();
        by.SetValue(OpenTipProperty, tip);
        tip.IsOpen = true;
        shown.Start();

        UIElementAutomationPeer.CreatePeerForElement(by)?.RaiseNotificationEvent(AutomationNotificationKind.ActionAborted,
            AutomationNotificationProcessing.ImportantMostRecent, ClipboardText.CouldNot, "TextNotCopied");

        void Close()
        {
            shown.Stop();
            tip.IsOpen = false;
        }
    }
}
