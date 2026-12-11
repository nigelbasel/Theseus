using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Theseus.App.Controls;

/// <summary>
/// The grips that resize a list's columns. The list view's own template leaves them unnamed, so a screen reader would
/// say "thumb".
/// </summary>
internal sealed class ColumnGrippers(ListView list)
{
    /// <summary>Names each grip by its column. The grips exist once the list has been laid out.</summary>
    public void Name()
    {
        foreach (Thumb gripper in Descendants(list).OfType<Thumb>().Where(thumb => thumb.Name == "PART_HeaderGripper"))
        {
            string? heading = (gripper.TemplatedParent as GridViewColumnHeader)?.Column?.Header switch
            {
                string text => text,
                TextBlock block => block.Text,
                _ => null,
            };
            AutomationProperties.SetName(gripper, string.IsNullOrEmpty(heading) ? "Resize the column" : $"Resize the {heading} column");
        }
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, index);
            yield return child;

            foreach (DependencyObject below in Descendants(child))
            {
                yield return below;
            }
        }
    }
}
