namespace Theseus.Model.Projects;

/// <summary>How well the factory works on one project, per step and per week, from what Theseus recorded of each step.</summary>
public sealed class ProjectMeasures
{
    private readonly string _project;
    private readonly TimeZoneInfo _zone;

    /// <summary>Measures a project.</summary>
    /// <param name="project">The project's name.</param>
    /// <param name="pieces">Its pieces of work, in the plan's order.</param>
    /// <param name="sentBack">Everything sent back, in any project.</param>
    /// <param name="zone">The time zone weeks start and end in.</param>
    public ProjectMeasures(string project, IReadOnlyList<PieceOfWork> pieces, IReadOnlyList<SentBack> sentBack, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(pieces);
        ArgumentNullException.ThrowIfNull(sentBack);

        _project = project;
        _zone = zone;
        List<StepMeasures> all = [.. pieces.Select(piece => Measured(piece, sentBack))];
        Steps = [.. all.Where(step => step.Passes.Count > 0 || step.SentBack.Count > 0)];
        LeftOut = all.Count - Steps.Count;
        Findings = new FindingCounts(Steps.SelectMany(step => step.Passes).SelectMany(pass => pass.Review.Findings));
        Weeks = ByWeek();
    }

    /// <summary>Each step that was checked or sent back, in the plan's order.</summary>
    public IReadOnlyList<StepMeasures> Steps { get; }

    /// <summary>How many steps have neither been checked nor sent back.</summary>
    public int LeftOut { get; }

    /// <summary>What every review found.</summary>
    public FindingCounts Findings { get; }

    /// <summary>Each week with something in it, latest first.</summary>
    public IReadOnlyList<WeekMeasures> Weeks { get; }

    /// <summary>How many steps have been reviewed and tested at least once.</summary>
    public int Checked => Steps.Count(step => step.Passes.Count > 0);

    /// <summary>How many steps came right.</summary>
    public int CameRight => Steps.Count(step => step.CameRight is not null);

    /// <summary>How many passes a step that came right took on average, or null with none.</summary>
    public double? AveragePasses => Average(Steps.Select(step => step.CameRight).OfType<CheckPass>());

    /// <summary>How many tests and hidden scenarios failed, over every pass.</summary>
    public int Failures => Steps.SelectMany(step => step.Passes).Sum(pass => pass.Failures);

    /// <summary>How many times the user sent a step back.</summary>
    public int SentBack => Steps.Sum(step => step.SentBack.Count);

    /// <summary>The local time of a moment.</summary>
    public DateTimeOffset Local(DateTimeOffset at) => TimeZoneInfo.ConvertTime(at, _zone);

    private StepMeasures Measured(PieceOfWork piece, IReadOnlyList<SentBack> sentBack) =>
        new(piece.Title.Length > 0 ? piece.Title : piece.Name, piece.ObjectiveNumber, piece.Checks.Passes,
            [.. sentBack.Where(sent => IsOf(sent, piece)).OrderBy(sent => sent.AtUtc)]);

    private bool IsOf(SentBack sent, PieceOfWork piece) => sent.Step is null
        ? piece.IsCurrentPiece && Same(sent.CardKey, piece.CardKey)
        : Same(sent.Project, _project) && Same(sent.Step, piece.Name);

    private List<WeekMeasures> ByWeek()
    {
        ILookup<DateOnly, CheckPass> passes = Steps.SelectMany(step => step.Passes).ToLookup(pass => Monday(pass.FinishedUtc));
        ILookup<DateOnly, CheckPass> cameRight = Steps.Select(step => step.CameRight).OfType<CheckPass>().ToLookup(pass => Monday(pass.FinishedUtc));
        ILookup<DateOnly, SentBack> sentBack = Steps.SelectMany(step => step.SentBack).ToLookup(sent => Monday(sent.AtUtc));

        return
        [
            .. passes.Select(week => week.Key).Union(sentBack.Select(week => week.Key)).OrderDescending()
                .Select(monday => new WeekMeasures(monday, cameRight[monday].Count(), Average(cameRight[monday]),
                    passes[monday].Sum(pass => pass.Review.Findings.Count), passes[monday].Sum(pass => pass.Failures), sentBack[monday].Count())),
        ];
    }

    private DateOnly Monday(DateTimeOffset at)
    {
        DateOnly day = DateOnly.FromDateTime(Local(at).DateTime);

        return day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
    }

    private static double? Average(IEnumerable<CheckPass> passes) => passes.Select(pass => (double?)pass.Pass).Average();

    private static bool Same(string? one, string? other) => string.Equals(one, other, StringComparison.OrdinalIgnoreCase);
}
