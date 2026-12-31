using System.Text.Json.Nodes;
using Theseus.Model.Projects.UseCases;

namespace Theseus.Model.Mcp;

/// <summary>
/// <c>settle_checks</c>: a project's lead decides what happens to a step whose review and tests did not settle: another pass,
/// the card sent back with a note, or the owner asked to decide, in the lead's words.
/// </summary>
public sealed class SettleChecksTool
{
    /// <summary>The tool's name.</summary>
    public const string Name = "settle_checks";

    private static readonly IReadOnlyDictionary<string, LeadChecksChoice> Choices = new Dictionary<string, LeadChecksChoice>(StringComparer.OrdinalIgnoreCase)
    {
        ["run_again"] = LeadChecksChoice.RunAgain,
        ["send_back"] = LeadChecksChoice.SendBack,
        ["ask_owner"] = LeadChecksChoice.AskOwner,
    };

    private readonly Func<string, string, LeadChecksChoice, string, string, Task<ProjectToolOutcome>> _settle;
    private readonly BoardPatience _patience;
    private readonly Action<string, string> _told;

    /// <summary>Creates the tool.</summary>
    /// <param name="settle">
    /// Carries out a choice on the board: by the caller's key, the building card's key, the choice, the lead's words and the owner's
    /// answer given in the lead's tab; what came of it.
    /// </param>
    /// <param name="patience">How long a call waits for the board.</param>
    /// <param name="told">Tells a card something later, by key, when the board was too busy to answer at once.</param>
    public SettleChecksTool(Func<string, string, LeadChecksChoice, string, string, Task<ProjectToolOutcome>> settle, BoardPatience patience, Action<string, string> told)
    {
        _settle = settle;
        _patience = patience;
        _told = told;
    }

    /// <summary>The tool's definition for tools/list.</summary>
    public static JsonObject Definition { get; } = new()
    {
        ["name"] = Name,
        ["description"] = "For a project's lead only: decide what happens to a step paused because its review and tests did not settle. "
                          + "run_again: its pause ends and another pass runs, on the work as it is committed (fix it yourself and commit first, if that is what it needs). "
                          + "send_back: its pause ends and its card works on your note. "
                          + "ask_owner: only when it needs the owner's decision; it stays paused and he is asked, in your words. "
                          + "When he answers you in your tab, give his answer as owners_answer with run_again or send_back: his question then leaves his Waits.",
        ["inputSchema"] = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["card"] = new JsonObject { ["type"] = "string", ["description"] = "The paused building card's key." },
                ["choice"] = new JsonObject
                {
                    ["type"] = "string",
                    ["enum"] = new JsonArray("run_again", "send_back", "ask_owner"),
                    ["description"] = "What happens next.",
                },
                ["note"] = new JsonObject
                {
                    ["type"] = "string",
                    ["description"] = "For send_back: what the card should do. For ask_owner: why the owner must decide, in a sentence he can read with no context, naming anything in the plan by its title.",
                },
                ["owners_answer"] = new JsonObject
                {
                    ["type"] = "string",
                    ["description"] = "When the owner was asked about this step and answered you in your tab: his answer, in his words.",
                },
            },
            ["required"] = new JsonArray("card", "choice"),
        },
    };

    /// <summary>Runs the tool for a session.</summary>
    public ProjectToolOutcome Call(McpSession session, JsonObject arguments)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(arguments);

        ToolArguments read = new ToolArguments(arguments);

        if (read.Text("card") is not { } card)
        {
            return ProjectToolOutcome.Refused("Give the paused building card's key as card.");
        }

        if (read.Text("choice") is not { } named || !Choices.TryGetValue(named, out LeadChecksChoice choice))
        {
            return ProjectToolOutcome.Refused("Give choice as run_again, send_back or ask_owner.");
        }

        Task<ProjectToolOutcome> settling = _settle(session.WorkstreamKey, card, choice, read.Text("note") ?? string.Empty, read.Text("owners_answer") ?? string.Empty);

        if (!_patience.Ended(settling))
        {
            _ = settling.ContinueWith(done => _told(session.WorkstreamKey, $"settle_checks for {card}: {Outcome(done).Text}"),
                CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);

            return new ProjectToolOutcome($"The board is busy, so your choice for {card} is being carried out now, and you are told what came of it. "
                                          + "Do not call settle_checks again for it.");
        }

        return Outcome(settling);
    }

    private static ProjectToolOutcome Outcome(Task<ProjectToolOutcome> done) =>
        done.IsCompletedSuccessfully ? done.Result : ProjectToolOutcome.Refused($"It could not be done: {done.Exception?.GetBaseException().Message}");
}
