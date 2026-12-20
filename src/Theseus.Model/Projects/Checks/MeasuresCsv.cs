using System.Globalization;
using Theseus.Model.Primitives;

namespace Theseus.Model.Projects;

/// <summary>A project's measures as CSV: a line for each pass of a step, and a line for each time one was sent back.</summary>
public sealed class MeasuresCsv(ProjectMeasures measures)
{
    private static readonly string[] PassHeadings = ["Pass", "Came right", "Tests run", "Tests failed", "Hidden scenarios failed", "Findings"];

    private readonly FindingKind[] _kinds = Enum.GetValues<FindingKind>();

    /// <summary>The file's text.</summary>
    public string Text
    {
        get
        {
            CsvText csv = new();
            csv.Line(["Record", "Objective", "Step", "When", .. PassHeadings,
                .. _kinds.Select(kind => $"Findings: {new FindingKindName(kind).Words}"), "What was sent back", "Reason"]);

            foreach (StepMeasures step in measures.Steps)
            {
                foreach (CheckPass pass in step.Passes)
                {
                    csv.Line(PassCells(step, pass));
                }

                foreach (SentBack sent in step.SentBack)
                {
                    csv.Line(SentBackCells(step, sent));
                }
            }

            return csv.ToString();
        }
    }

    private List<string> PassCells(StepMeasures step, CheckPass pass)
    {
        FindingCounts findings = new(pass.Review.Findings);

        return
        [
            "Pass", step.Objective ?? string.Empty, step.Step, When(pass.FinishedUtc), Number(pass.Pass), pass.IsClean ? "yes" : "no",
            Number(pass.Tests.Run), Number(pass.Tests.Failed), Number(pass.Tests.ScenariosFailed), Number(findings.Total),
            .. _kinds.Select(kind => Number(findings.Of(kind))), string.Empty, string.Empty,
        ];
    }

    private List<string> SentBackCells(StepMeasures step, SentBack sent) =>
    [
        "Sent back", step.Objective ?? string.Empty, step.Step, When(sent.AtUtc),
        .. Enumerable.Repeat(string.Empty, PassHeadings.Length + _kinds.Length), sent.What, sent.Reason,
    ];

    private string When(DateTimeOffset at) => measures.Local(at).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    private static string Number(int count) => count.ToString(CultureInfo.InvariantCulture);
}
