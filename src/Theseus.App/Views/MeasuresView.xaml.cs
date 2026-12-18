using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Theseus.App.Controls;
using Theseus.App.ViewModels;

namespace Theseus.App.Views;

/// <summary>The Measures tab of the project view.</summary>
public partial class MeasuresView : UserControl
{
    /// <summary>Creates the view.</summary>
    public MeasuresView()
    {
        InitializeComponent();
        WeekList.SizeChanged += (_, _) => new ColumnGrippers(WeekList).Name();
        StepList.SizeChanged += (_, _) => new ColumnGrippers(StepList).Name();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is MeasuresViewModel measures)
            {
                measures.AskSavePath ??= AskSavePath;
            }
        };
    }

    private string? AskSavePath(string name)
    {
        SaveFileDialog dialog = new() { FileName = name, Filter = "CSV file (*.csv)|*.csv", OverwritePrompt = true };

        return dialog.ShowDialog(Window.GetWindow(this)) == true ? dialog.FileName : null;
    }
}
