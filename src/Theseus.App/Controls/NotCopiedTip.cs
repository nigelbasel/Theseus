using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Theseus.App.Services;

namespace Theseus.App.Controls;

internal sealed class NotCopiedTip : ToolTip
{
    public NotCopiedTip(FrameworkElement by)
    {
        object? usual = by.ToolTip;
        Content = ClipboardText.CouldNot;
        PlacementTarget = by;
        Placement = PlacementMode.Bottom;
        StaysOpen = false;
        Closed += (_, _) => by.ToolTip = usual;
        by.ToolTip = this;
        IsOpen = true;

        UIElementAutomationPeer.CreatePeerForElement(by)?.RaiseNotificationEvent(AutomationNotificationKind.ActionAborted,
            AutomationNotificationProcessing.ImportantMostRecent, ClipboardText.CouldNot, "TextNotCopied");
    }
}
