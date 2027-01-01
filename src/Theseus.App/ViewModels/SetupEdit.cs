using Theseus.Model.Domain;

namespace Theseus.App.ViewModels;

/// <summary>What the owner changed of what a card's plan and setup hold: only that is saved, so what else has changed on the card meanwhile is kept.</summary>
/// <param name="Before">The card at the press.</param>
/// <param name="After">The card with what was typed.</param>
public sealed record SetupEdit(Workstream Before, Workstream After)
{
    /// <summary>The workstream with what was changed.</summary>
    public Workstream On(Workstream now)
    {
        ArgumentNullException.ThrowIfNull(now);

        return now with
        {
            Title = Changed(Before.Title, After.Title, now.Title),
            WorkingDirectory = Changed(Before.WorkingDirectory, After.WorkingDirectory, now.WorkingDirectory),
            AddDirectories = Changed(Before.AddDirectories, After.AddDirectories, now.AddDirectories),
            Prompt = Changed(Before.Prompt, After.Prompt, now.Prompt),
            BoardOrder = Changed(Before.BoardOrder, After.BoardOrder, now.BoardOrder),
            StatusDocumentPath = Changed(Before.StatusDocumentPath, After.StatusDocumentPath, now.StatusDocumentPath),
            WindowGroup = Changed(Before.WindowGroup, After.WindowGroup, now.WindowGroup),
            EveryStartPrompt = Changed(Before.EveryStartPrompt, After.EveryStartPrompt, now.EveryStartPrompt),
        };
    }

    /// <summary>The plan with what was changed of what a plan holds.</summary>
    public SessionPlan On(SessionPlan now)
    {
        ArgumentNullException.ThrowIfNull(now);

        return now with
        {
            Title = Changed(Before.Title, After.Title, now.Title),
            Cwd = Changed(Before.WorkingDirectory, After.WorkingDirectory, now.Cwd),
            AddDirs = Changed(Before.AddDirectories, After.AddDirectories, now.AddDirs),
            Prompt = Changed(Before.Prompt, After.Prompt, now.Prompt),
        };
    }

    /// <summary>The workstream without what was changed, where nothing has changed it again since.</summary>
    public Workstream Undone(Workstream now)
    {
        ArgumentNullException.ThrowIfNull(now);

        return now with
        {
            Title = PutBack(Before.Title, After.Title, now.Title),
            WorkingDirectory = PutBack(Before.WorkingDirectory, After.WorkingDirectory, now.WorkingDirectory),
            AddDirectories = PutBack(Before.AddDirectories, After.AddDirectories, now.AddDirectories),
            Prompt = PutBack(Before.Prompt, After.Prompt, now.Prompt),
            BoardOrder = PutBack(Before.BoardOrder, After.BoardOrder, now.BoardOrder),
            StatusDocumentPath = PutBack(Before.StatusDocumentPath, After.StatusDocumentPath, now.StatusDocumentPath),
            WindowGroup = PutBack(Before.WindowGroup, After.WindowGroup, now.WindowGroup),
            EveryStartPrompt = PutBack(Before.EveryStartPrompt, After.EveryStartPrompt, now.EveryStartPrompt),
        };
    }

    private static T Changed<T>(T before, T after, T now) => IsSame(before, after) ? now : after;

    private static T PutBack<T>(T before, T after, T now) => IsSame(now, after) ? before : now;

    private static bool IsSame<T>(T one, T other) =>
        one is IReadOnlyList<string> some && other is IReadOnlyList<string> others
            ? some.SequenceEqual(others, StringComparer.Ordinal)
            : EqualityComparer<T>.Default.Equals(one, other);
}
