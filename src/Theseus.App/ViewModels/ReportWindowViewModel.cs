using System.IO;
using Theseus.Model.Markdown;
using Theseus.Model.Projects;

namespace Theseus.App.ViewModels;

/// <summary>
/// The Report window: a report's summary, with the whole report beside it, read off the window's thread. Accept is offered once
/// the summary shows; Send back needs the user's words or notes, which go to the card as its next instruction.
/// </summary>
public sealed class ReportWindowViewModel : ObservableObject
{
    private readonly Func<string, string?> _accept;
    private readonly Func<string, string, SendBackOutcome> _sendBack;
    private readonly Action<string> _openInEditor;
    private IReadOnlyList<MarkdownBlock> _blocks = [];
    private bool _isLoaded;
    private IReadOnlyList<MarkdownBlock> _summary = [];
    private bool _isWhole;
    private bool _isDecided;
    private bool _isSendingBack;
    private string _reason = string.Empty;
    private string _notice = string.Empty;
    private bool _namesNoCriteria;
    private string _criteriaWarning = string.Empty;

    /// <summary>Creates the window's model.</summary>
    /// <param name="report">The report.</param>
    /// <param name="accept">Accepts the report by its link; why not, or null when accepted.</param>
    /// <param name="sendBack">Sends the report back by its link with the user's reason; what was done, for the notice.</param>
    /// <param name="openInEditor">Opens a file in its editor.</param>
    public ReportWindowViewModel(ReportToRead report, Func<string, string?> accept, Func<string, string, SendBackOutcome> sendBack, Action<string> openInEditor)
    {
        Report = report ?? throw new ArgumentNullException(nameof(report));
        _accept = accept;
        _sendBack = sendBack;
        _openInEditor = openInEditor;
        AcceptCommand = new Command(_ => Accept(), _ => CanAccept, this);
        AskSendBackCommand = new Command(_ => IsSendingBack = true, _ => CanDecide && !_isSendingBack, this);
        SendBackCommand = new Command(_ => SendBack(), _ => _isSendingBack && CanDecide && !Reasoned.IsEmpty, this);
        CancelSendBackCommand = new Command(_ =>
        {
            IsSendingBack = false;
            Reason = string.Empty;
        }, _ => _isSendingBack, this);
        _isWhole = !HasSummary;
        SummaryCommand = new Command(_ => IsWhole = false, _ => HasSummary, this);
        WholeCommand = new Command(_ => IsWhole = true);
        OpenInEditorCommand = new Command(_ => _openInEditor(report.Document), _ => File.Exists(report.Document), this);
        SaveAsPdfCommand = new Theseus.ViewModels.Primitives.AsyncCommand(_ => SavePdfAsync(), failed => Notice = $"The PDF was not saved: {failed.Message}",
            _ => SaveAsPdf is not null && _isLoaded, this);
    }

    /// <summary>Runs what is done in the background, named on the busy line; set by the app.</summary>
    public ShownWork Work { get; init; } = ShownWork.Unshown;

    /// <summary>Saves the document as PDF beside it and returns the PDF's path; null where the window offers no PDF.</summary>
    public Func<Task<string>>? SaveAsPdf { get; init; }

    /// <summary>Whether Save as PDF is offered.</summary>
    public bool HasSaveAsPdf => SaveAsPdf is not null;

    /// <summary>Saves the document as PDF.</summary>
    public Theseus.ViewModels.Primitives.AsyncCommand SaveAsPdfCommand { get; }

    /// <summary>The report shown.</summary>
    public ReportToRead Report { get; }

    /// <summary>The window's title: the card's name.</summary>
    public string Title => Report.CardTitle;

    /// <summary>The report's full path, to be copied.</summary>
    public string Path => Report.Document;

    /// <summary>The report's blocks once read; empty until then.</summary>
    public IReadOnlyList<MarkdownBlock> Blocks => _blocks;

    /// <summary>The summary's blocks once the report is read; empty until then, or when it has none.</summary>
    public IReadOnlyList<MarkdownBlock> Summary => _summary;

    /// <summary>Whether the report has a summary to be decided on.</summary>
    public bool HasSummary => Report.Summary is not null;

    /// <summary>Whether the whole report is shown rather than its summary.</summary>
    public bool IsWhole
    {
        get => _isWhole;
        private set
        {
            if (Set(ref _isWhole, value))
            {
                Raise(nameof(IsSummary));
            }
        }
    }

    /// <summary>Whether the summary is shown.</summary>
    public bool IsSummary => !_isWhole;

    /// <summary>Shows the summary.</summary>
    public Command SummaryCommand { get; }

    /// <summary>Shows the whole report.</summary>
    public Command WholeCommand { get; }

    /// <summary>The user's notes on its passages.</summary>
    public PassageNotesViewModel Notes { get; init; } = new(null, string.Empty);

    private SendBackReason Reasoned => new(_reason, Notes.Made);

    /// <summary>Each step's review and tests, above an objective's finished report.</summary>
    public string Checks => string.Join(Environment.NewLine, Report.Checks);

    /// <summary>Whether there are checks to show that no summary gives.</summary>
    public bool HasChecks => !HasSummary && Report.Checks.Count > 0;

    /// <summary>Said before Accept when accepting would tick nothing, since its <c>Delivers:</c> line names no criterion.</summary>
    public const string NoCriteriaWarning = "This report names no criteria, so accepting it ticks nothing.";

    /// <summary>What accepting it does not tick, or ticks by number alone; empty when there is nothing to say.</summary>
    public string CriteriaWarning
    {
        get => _criteriaWarning;
        private set => Set(ref _criteriaWarning, value);
    }

    /// <summary>Whether there is a warning about its criteria.</summary>
    public bool HasCriteriaWarning => _criteriaWarning.Length > 0;

    /// <summary>Whether it is an objective's finished report whose <c>Delivers:</c> line names no criterion.</summary>
    public bool NamesNoCriteria
    {
        get => _namesNoCriteria;
        private set => Set(ref _namesNoCriteria, value);
    }

    /// <summary>Whether the report has been read from disk.</summary>
    public bool IsLoaded
    {
        get => _isLoaded;
        private set => Set(ref _isLoaded, value);
    }

    /// <summary>Whether Accept and Send back are offered: the user decides this report, and has not yet.</summary>
    public bool CanDecide => Report.IsDecidedHere && !_isDecided;

    /// <summary>Whether Accept can be pressed: offered, read, and not sending it back.</summary>
    public bool CanAccept => CanDecide && _isLoaded && !_isSendingBack;

    /// <summary>The line at the foot: who decides this report when the user does not.</summary>
    public string FootLine => Report.Gate ?? string.Empty;

    /// <summary>Whether the reason box shows.</summary>
    public bool IsSendingBack
    {
        get => _isSendingBack;
        private set => Set(ref _isSendingBack, value);
    }

    /// <summary>Why the user sends it back, given to the card with their notes, exactly as typed.</summary>
    public string Reason
    {
        get => _reason;
        set => Set(ref _reason, value ?? string.Empty);
    }

    /// <summary>What was done, or why not.</summary>
    public string Notice
    {
        get => _notice;
        private set => Set(ref _notice, value);
    }

    /// <summary>Accepts the report.</summary>
    public Command AcceptCommand { get; }

    /// <summary>Shows the reason box.</summary>
    public Command AskSendBackCommand { get; }

    /// <summary>Sends the report back with the reason.</summary>
    public Command SendBackCommand { get; }

    /// <summary>Puts the reason box away.</summary>
    public Command CancelSendBackCommand { get; }

    /// <summary>Opens the report in its editor.</summary>
    public Command OpenInEditorCommand { get; }

    /// <summary>Reads and parses the report off the calling thread, then shows it.</summary>
    /// <param name="read">Reads a file's text; null when it cannot be read.</param>
    public async Task LoadAsync(Func<string, string?> read)
    {
        ArgumentNullException.ThrowIfNull(read);

        string path = Report.Document;
        (string? shown, IReadOnlyList<MarkdownBlock> blocks, IReadOnlyList<MarkdownBlock> summary, bool namesNone, string? warning) = await Work.Run($"Reading {Title}…", () =>
        {
            string? text = read(path);

            return (text, MarkdownParser.Blocks(text ?? $"*The report cannot be read: {path}*"),
                Report.Summary is { } summarise ? MarkdownParser.Blocks(summarise(text ?? string.Empty).Text) : [],
                text is not null && new DeliveredCriteria(text).Criteria.Count == 0,
                text is null ? null : Report.CriteriaWarning?.Invoke(text));
        }).ConfigureAwait(true);
        _blocks = blocks;
        _summary = summary;
        Notes.Show(shown ?? string.Empty, CanDecide && shown is not null);
        NamesNoCriteria = Report.TicksCriteria && namesNone;
        CriteriaWarning = warning ?? string.Empty;
        Raise(nameof(HasCriteriaWarning));
        IsLoaded = true;
        Raise(nameof(Blocks));
        Raise(nameof(CanAccept));
    }

    private async Task SavePdfAsync()
    {
        Notice = "Saving as PDF…";

        try
        {
            using BusyScope shown = Work.Begin($"Saving {Title} as PDF…");
            string path = await SaveAsPdf!().ConfigureAwait(true);
            Notice = $"Saved as PDF: {path}";
        }
        catch (PdfPrintingUnavailableException refused)
        {
            Notice = $"The PDF was not saved: {refused.Message}";
        }
    }

    private void Accept()
    {
        if (_accept(Report.LinkId) is { } refusal)
        {
            Notice = refusal;

            return;
        }

        Notes.Accepted();
        Decided("Accepted.");
    }

    private void SendBack()
    {
        SendBackOutcome outcome = _sendBack(Report.LinkId, Reasoned.Text);
        IsSendingBack = false;

        if (outcome.Refusal is { } refusal)
        {
            Notice = refusal;

            return;
        }

        Notes.Sent();
        Decided($"Sent back. {outcome.Told}");
    }

    private void Decided(string notice)
    {
        _isDecided = true;
        Notice = notice;
        Raise(nameof(CanDecide));
        Raise(nameof(CanAccept));
        Raise(nameof(FootLine));
    }
}
