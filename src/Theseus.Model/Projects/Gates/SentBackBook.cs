using System.Text.Json;
using Theseus.Model.Persistence;

namespace Theseus.Model.Projects;

/// <summary>
/// The send-backs each card shows until it reports again, by card, and the history of every one, kept across restarts.
/// </summary>
public sealed class SentBackBook
{
    private readonly JsonDocumentStore<Dictionary<string, SentBack>> _store;
    private readonly JsonLinesLog<SentBack> _history;
    private readonly object _gate = new();
    private Dictionary<string, SentBack>? _sent;
    private List<SentBack>? _past;

    /// <summary>Creates the book over its two files: the latest per card, read when first asked, and the history.</summary>
    public SentBackBook(string path, string historyPath, StoreHealth? health = null)
    {
        _store = new JsonDocumentStore<Dictionary<string, SentBack>>(path, "what you sent back", StoreFailureMode.ReadOnly, health,
            options: JsonSerializerOptions.Default);
        _history = new JsonLinesLog<SentBack>(historyPath);
        Saves = new SavesInTurn(Queue, _store);
    }

    /// <summary>Writes what each card was last sent back to its file after each change.</summary>
    public SavesInTurn Saves { get; }

    /// <summary>Adds each send-back to the history's file.</summary>
    public SavesInTurn HistorySaves => _history.Saves;

    /// <summary>Reads both files now, so that no later call waits for the disk.</summary>
    public void ReadAhead() => History();

    /// <summary>What was last sent back to a card and not yet answered, or null.</summary>
    public SentBack? Of(string cardKey)
    {
        lock (_gate)
        {
            return Sent().GetValueOrDefault(cardKey);
        }
    }

    /// <summary>Records a send-back, replacing an earlier one to the same card.</summary>
    public void Add(SentBack sent)
    {
        ArgumentNullException.ThrowIfNull(sent);

        lock (_gate)
        {
            Sent()[sent.CardKey] = sent;
            Past().Add(sent);
        }

        Saves.Save();
        _history.Append(sent);
    }

    /// <summary>
    /// Everything sent back, oldest first: the history, and any unanswered send-back the store holds that the history lacks.
    /// </summary>
    public IReadOnlyList<SentBack> History()
    {
        lock (_gate)
        {
            return [.. Past().Concat(Sent().Values).Distinct().OrderBy(sent => sent.AtUtc)];
        }
    }

    /// <summary>The card has reported again, so its send-back is answered; whether there was one.</summary>
    public bool Answered(string cardKey)
    {
        lock (_gate)
        {
            if (!Sent().Remove(cardKey))
            {
                return false;
            }
        }

        Saves.Save();

        return true;
    }

    private bool Queue()
    {
        lock (_gate)
        {
            return _store.Queue(Sent());
        }
    }

    private List<SentBack> Past() => _past ??= [.. _history.Read()];

    private Dictionary<string, SentBack> Sent() =>
        _sent ??= new Dictionary<string, SentBack>(_store.Load() ?? [], StringComparer.OrdinalIgnoreCase);
}
