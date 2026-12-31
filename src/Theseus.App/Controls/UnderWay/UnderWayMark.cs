using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Theseus.App.Controls.UnderWay;

/// <summary>The busy line's running bar, drawn along the foot of what was pressed. It takes no clicks and moves nothing.</summary>
internal sealed class UnderWayMark : Adorner
{
    private const double Thickness = 2;

    private readonly ProgressBar _bar = new() { IsIndeterminate = true, Height = Thickness, MinHeight = Thickness };
    private readonly AdornerLayer _layer;

    public UnderWayMark(UIElement pressed, AdornerLayer layer)
        : base(pressed)
    {
        _layer = layer;
        IsHitTestVisible = false;
        AutomationProperties.SetName(_bar, PressMarks.Status);
        AddVisualChild(_bar);
        layer.Add(this);
    }

    protected override int VisualChildrenCount => 1;

    public void Remove() => _layer.Remove(this);

    protected override Visual GetVisualChild(int index) => _bar;

    protected override Size MeasureOverride(Size constraint)
    {
        Size pressed = AdornedElement.RenderSize;
        _bar.Measure(pressed);

        return pressed;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        _bar.Arrange(new Rect(0, Math.Max(0, finalSize.Height - Thickness), finalSize.Width, Thickness));

        return finalSize;
    }
}
