using Theseus.Model.Domain;
using Theseus.Model.Projects;

namespace Theseus.Tests.Projects.Checks;

/// <summary>The board's Review and Tests cards, remembering what was made, started, told and paused.</summary>
internal sealed class FakeCheckCards : ICheckCards
{
    public List<(WorkstreamRole Role, IReadOnlyList<string> Reach)> Made { get; } = [];

    public List<(string Key, string Brief)> Started { get; } = [];

    public List<(string Card, string Text, bool Start)> Told { get; } = [];

    public List<(string Builder, string Text)> ToldLead { get; } = [];

    public List<(string Card, string Reason)> Paused { get; } = [];

    public HashSet<string> Running { get; } = [];

    public Dictionary<string, string> Briefs { get; } = [];

    public HashSet<WorkstreamRole> CannotMake { get; } = [];

    public Dictionary<string, string> Refusals { get; } = [];

    public string CardFor(CheckStepFacts step, WorkstreamRole role, IReadOnlyList<string> reach, string brief)
    {
        if (CannotMake.Contains(role))
        {
            throw new InvalidOperationException($"{role} card could not be made");
        }

        Made.Add((role, reach));
        string key = role == WorkstreamRole.Reviewer ? "review-card" : "tests-card";
        Briefs[key] = brief;

        return key;
    }

    public bool IsRunning(string key) => Running.Contains(key);

    public string? Start(string key, string brief)
    {
        if (Refusals.TryGetValue(key, out string? why))
        {
            return why;
        }

        Started.Add((key, brief));

        return null;
    }

    /// <summary>Thrown by the next telling of the building card, once.</summary>
    public Exception? CannotTell { get; set; }

    /// <summary>Cards no telling reaches: they are not running, and a start is refused.</summary>
    public HashSet<string> Unreachable { get; } = [];

    public bool Tell(string builder, string text, bool start)
    {
        if (CannotTell is { } why)
        {
            CannotTell = null;

            throw why;
        }

        Told.Add((builder, text, start));

        return !Unreachable.Contains(builder);
    }

    public bool HasLead { get; set; } = true;

    public bool TellLead(string builder, string text)
    {
        if (HasLead)
        {
            ToldLead.Add((builder, text));
        }

        return HasLead;
    }

    public string LeadKey { get; set; } = "lead";

    public string? LeadOf(string builder) => HasLead ? LeadKey : null;

    public List<string> PausesLifted { get; } = [];

    public void LiftPause(string builder) => PausesLifted.Add(builder);

    public void Pause(string builder, string reason) => Paused.Add((builder, reason));
}
