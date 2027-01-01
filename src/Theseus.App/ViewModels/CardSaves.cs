using Theseus.Model.Domain;

namespace Theseus.App.ViewModels;

/// <summary>
/// What is being saved of each card in the background. A card shows it from the press on, however often the board is laid
/// out meanwhile, and the saves of one card are written in the order they were asked for. Used on the window's thread.
/// </summary>
public sealed class CardSaves
{
    private readonly Dictionary<string, List<(SetupEdit Edit, Task Ended)>> _underWay = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>A workstream as read, with what is still being saved of it.</summary>
    public Workstream With(Workstream read)
    {
        ArgumentNullException.ThrowIfNull(read);

        return UnderWay(read.Key).Aggregate(read, (workstream, save) => save.Edit.On(workstream));
    }

    /// <summary>When every save of a card asked for so far has ended, whether or not it worked.</summary>
    public Task Ended(string key) => UnderWay(key) is [.., (SetupEdit _, Task ended)] ? ended : Task.CompletedTask;

    /// <summary>Saves what was changed on a card, once its earlier saves have ended.</summary>
    /// <param name="key">The card.</param>
    /// <param name="edit">What was changed.</param>
    /// <param name="save">Does the saving.</param>
    public async Task InTurn(string key, SetupEdit edit, Func<Task> save)
    {
        ArgumentNullException.ThrowIfNull(save);

        Task earlier = Ended(key);
        TaskCompletionSource ended = new();
        _underWay[key] = [.. UnderWay(key), (edit, ended.Task)];

        try
        {
            await earlier;
            await save();
        }
        finally
        {
            _underWay[key].RemoveAll(each => each.Ended == ended.Task);
            ended.SetResult();
        }
    }

    private IReadOnlyList<(SetupEdit Edit, Task Ended)> UnderWay(string key) => _underWay.GetValueOrDefault(key) ?? [];
}
