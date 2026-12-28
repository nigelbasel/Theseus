using System.ComponentModel;
using System.Windows;
using System.Windows.Documents;
using Theseus.App.Markdown;
using Theseus.App.ViewModels;

namespace Theseus.App;

/// <summary>The Report window: a report's summary, drawn, with the whole report one press away and the user's notes beside it.</summary>
public partial class ReportWindow : Window
{
    private readonly ReportWindowViewModel _model;
    private readonly NotedDocumentView _noted;
    private FlowDocument? _summary;
    private FlowDocument? _whole;

    /// <summary>Creates the window on its model.</summary>
    public ReportWindow(ReportWindowViewModel model)
    {
        InitializeComponent();
        _model = model ?? throw new ArgumentNullException(nameof(model));
        DataContext = model;
        _noted = new NotedDocumentView(ReportView, model.Notes, part => (ReferenceEquals(part, _summary) ? model.SummaryCommand : model.WholeCommand).Execute(null));
        ReportView.AddHandler(Hyperlink.RequestNavigateEvent, new RoutedEventHandler((_, e) =>
        {
            if (e is System.Windows.Navigation.RequestNavigateEventArgs navigate)
            {
                MarkdownRenderer.Follow(navigate.Uri);
                e.Handled = true;
            }
        }));
        model.PropertyChanged += OnModelChanged;
        Closing += (_, _) => model.Notes.Keep();
        Loaded += (_, _) =>
        {
            Draw();
            ReportView.Focus();
        };
    }

    /// <summary>The model it shows.</summary>
    public ReportWindowViewModel Model => _model;

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ReportWindowViewModel.Blocks))
        {
            Draw();
        }
        else if (e.PropertyName == nameof(ReportWindowViewModel.IsWhole))
        {
            ShowPart();
        }
    }

    private void Draw()
    {
        if (!_model.IsLoaded)
        {
            return;
        }

        _summary = MarkdownRenderer.Render(_model.Summary, MarkdownRenderer.WindowWidth);
        _whole = MarkdownRenderer.Render(_model.Blocks, MarkdownRenderer.WindowWidth);
        _noted.Mark(_whole, _summary);
        ShowPart();
    }

    private void ShowPart()
    {
        if ((_model.IsWhole ? _whole : _summary) is { } document)
        {
            _noted.Show(document);
        }
    }

    private void OnClose(object sender, RoutedEventArgs e) => Close();
}
