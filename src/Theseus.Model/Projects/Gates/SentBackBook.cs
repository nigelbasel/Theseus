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
    }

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
            Dictionary<string, SentBack> all = Sent();
            all[sent.CardKey] = sent;
            _store.Save(all);
            Past().Add(sent);
        }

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
            Dictionary<string, SentBack> all = Sent();

            if (!all.Remove(cardKey))
            {
                return false;
            }

            _store.Save(all);

            return true;
        }
    }

    private List<SentBack> Past() => _past ??= [.. _history.Read()];

    private Dictionary<string, SentBack> Sent() =>
        _sent ??= new Dictionary<string, SentBack>(_store.Load() ?? [], StringComparer.OrdinalIgnoreCase);
}
