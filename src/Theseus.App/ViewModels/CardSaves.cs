using Theseus.Model.Domain;

namespace Theseus.App.ViewModels;

/// <summary>
/// What is being saved of each card in the background. A card shows it from the press on, however often the board is laid
/// out meanwhile, and the saves of one card are written in the order they were asked for. Used on the window's thread.
/// </summary>
public sealed class CardSaves
{
    private readonly Dictionary<string, (Func<Workstream, Workstream> Typed, Task Ended)> _underWay = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>A workstream as read, with what is still being saved of it.</summary>
    public Workstream With(Workstream read)
    {
        ArgumentNullException.ThrowIfNull(read);

        return _underWay.TryGetValue(read.Key, out (Func<Workstream, Workstream> Typed, Task Ended) save) ? save.Typed(read) : read;
    }

    /// <summary>When every save of a card asked for so far has ended, whether or not it worked.</summary>
    public Task Ended(string key) => _underWay.TryGetValue(key, out (Func<Workstream, Workstream> Typed, Task Ended) save) ? save.Ended : Task.CompletedTask;

    /// <summary>Saves what was typed on a card, once its earlier saves have ended.</summary>
    /// <param name="key">The card.</param>
    /// <param name="typed">Puts what was typed on a workstream.</param>
    /// <param name="save">Does the saving.</param>
    public async Task InTurn(string key, Func<Workstream, Workstream> typed, Func<Task> save)
    {
        ArgumentNullException.ThrowIfNull(save);

        Task earlier = Ended(key);
        TaskCompletionSource ended = new();
        _underWay[key] = (typed, ended.Task);

        try
        {
            await earlier;
            await save();
        }
        finally
        {
            if (_underWay[key].Ended == ended.Task)
            {
                _underWay.Remove(key);
            }

            ended.SetResult();
        }
    }
}
