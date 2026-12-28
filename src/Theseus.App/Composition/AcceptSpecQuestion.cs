using System.Windows;
using Theseus.App.ViewModels;
using Theseus.Model.Projects;

namespace Theseus.App.Composition;

/// <summary>Asks whether a spec is accepted, with Send back… beside Accept, so it can go back from wherever it was asked.</summary>
public sealed class AcceptSpecQuestion(ShellViewModel shell, Func<Window?> owner)
{
    /// <summary>Asks; true when it is accepted. Sent back, its card has been given the reason.</summary>
    public bool Ask(SpecAtGate spec, string question)
    {
        ArgumentNullException.ThrowIfNull(spec);

        bool? answer = new QuestionWindow("Accept spec?", question, "_Accept spec", "Send _back…") { Owner = owner() }.Ask();

        if (answer == false && shell.Reports?.AskReason?.Invoke(new ReasonAsked(spec)) is { } reason)
        {
            shell.RejectSpec(spec, shell.Reports.WithNotes(spec, reason));
        }

        return answer == true;
    }
}
