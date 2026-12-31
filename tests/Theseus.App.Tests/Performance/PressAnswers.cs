using System.Reflection;
using Theseus.App.ViewModels;
using Theseus.Model.Projects;

namespace Theseus.Tests.Performance;

/// <summary>
/// Answers what a command asks before it works, as a user who goes ahead would. A question nobody answers is a No to the
/// app, so a press would end there and look quick.
/// </summary>
internal sealed class PressAnswers(StagedShell staged)
{
    private static readonly string[] Questions = ["Ask", "Confirm", "Choose"];

    private ShellViewModel Shell => staged.Shell;

    /// <summary>Has every question the shell can ask answered.</summary>
    public void Give()
    {
        Shell.ConfirmProjectClose = (_, _, _) => true;
        Shell.ConfirmProjectCard = (_, _) => true;
        Shell.ConfirmFlaggedStart = (_, _) => true;
        Shell.ConfirmAcceptSpec = (_, _) => true;
        Shell.AskStartRequest = (_, _) => true;
        Shell.AskRefusedStart = (_, _, _) => true;
        Shell.AskProjectProperties = _ => true;
        Shell.AskNewProject = (_, title, _) => new NewProjectDetails($"started-{Guid.NewGuid():N}", title.Length > 0 ? title : "Started here", "Find out.", "me/started");
        Shell.AskAddToProject = (projects, slug, _) => new AddToProjectChoice(projects[0].Name, projects[0].Objectives[0].Number, slug);
        Shell.PlanAsks = new PlanAsks(() => new NewObjective("Another objective", ["It holds."]), (_, _, _) => 0) { Reason = _ => "It is not needed." };
        Shell.AskText = (_, _, _) => "another";
        Shell.AskDuty = _ => true;
        Shell.AskAnswer = question =>
        {
            question.OwnWords = "Either.";

            return question;
        };
        Shell.ConfirmDutyDelete = _ => true;
        Shell.AskChecklist = list =>
        {
            foreach (ChecklistRowViewModel row in list.Rows)
            {
                row.IsTicked = true;
            }

            return list.Ticked;
        };
        Shell.FirstRun.ConfirmChange = _ => true;
        Shell.Time.AskSavePath = (name, _) => InReports(name);
        Shell.Settings.AskValue = (_, _, _) => "3";

        foreach (GuardViewModel guard in Shell.Settings.Guards)
        {
            guard.ConfirmChange = _ => true;
        }

        if (Shell.Settings.AutoMode is { } autoMode)
        {
            autoMode.ConfirmChange = _ => true;
        }

        if (Shell.Settings.FolderTrust is { } trust)
        {
            trust.ChooseFolder = () => staged.Fixture.Folders.Reports;
        }
    }

    /// <summary>Answers the questions of what is made only once it is shown.</summary>
    public void GiveTo(IEnumerable<object> shown)
    {
        foreach (MeasuresViewModel measures in shown.OfType<MeasuresViewModel>())
        {
            measures.AskSavePath = InReports;
        }
    }

    /// <summary>The questions these view models could ask that nobody answers.</summary>
    public static IReadOnlyList<string> Unanswered(IEnumerable<object> shown) =>
        [.. shown.SelectMany(owner => owner.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => typeof(Delegate).IsAssignableFrom(property.PropertyType) && property.CanRead && property.GetIndexParameters().Length == 0
                && Questions.Any(asks => property.Name.StartsWith(asks, StringComparison.Ordinal)) && property.GetValue(owner) is null)
            .Select(property => $"{property.DeclaringType!.Name}.{property.Name}")).Distinct().Order(StringComparer.Ordinal)];

    private string InReports(string name) => Path.Combine(staged.Fixture.Folders.Reports, name);
}
