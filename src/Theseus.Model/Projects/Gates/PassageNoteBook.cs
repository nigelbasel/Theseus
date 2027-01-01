using System.Text.Json;
using Theseus.Model.Persistence;

namespace Theseus.Model.Projects;

/// <summary>
/// The owner's notes on passages of reports and specs, by document: those not sent yet, kept until their version is replaced, and
/// those last sent, which the next version is marked with.
/// </summary>
public sealed class PassageNoteBook
{
    private readonly JsonDocumentStore<Dictionary<string, NotedDocument>> _store;
    private readonly object _gate = new();
    private Dictionary<string, NotedDocument>? _documents;

    /// <summary>Creates the book over its file, read when first asked.</summary>
    public PassageNoteBook(string path, StoreHealth? health = null)
    {
        _store = new JsonDocumentStore<Dictionary<string, NotedDocument>>(path, "your notes on documents", StoreFailureMode.ReadOnly, health,
            options: JsonSerializerOptions.Default);
        Saves = new SavesInTurn(Queue, _store);
    }

    /// <summary>Writes the notes to their file after each change.</summary>
    public SavesInTurn Saves { get; }

    /// <summary>Reads the file now, so that no later call waits for the disk.</summary>
    public void ReadAhead() => _store.Load();

    /// <summary>The notes not sent yet on this version of a document.</summary>
    public IReadOnlyList<PassageNote> Unsent(string document, string version) =>
        Of(document).Unsent is { } unsent && unsent.Version == version ? unsent.Notes : [];

    /// <summary>Whether any version of a document has notes not sent yet.</summary>
    public bool HasUnsent(string document) => Of(document).Unsent is not null;

    /// <summary>The notes an earlier version of a document was sent back with, when this one is the next.</summary>
    public IReadOnlyList<PassageNote> SentOnEarlier(string document, string version) =>
        Of(document).Sent is { } sent && sent.Version != version ? sent.Notes : [];

    /// <summary>Keeps the notes made on a version, not sent yet; those on a version it replaced are dropped.</summary>
    public void Keep(string document, string version, IReadOnlyList<PassageNote> notes) =>
        Change(document, noted => noted with { Unsent = notes.Count == 0 ? null : new NotedVersion(version, notes) });

    /// <summary>A version was sent back with these notes.</summary>
    public void Sent(string document, string version, IReadOnlyList<PassageNote> notes) =>
        Change(document, _ => new NotedDocument(Sent: notes.Count == 0 ? null : new NotedVersion(version, notes)));

    /// <summary>A document was accepted, so nothing said about it is still open.</summary>
    public void Accepted(string document) => Change(document, _ => new NotedDocument());

    private NotedDocument Of(string document)
    {
        lock (_gate)
        {
            return Documents().GetValueOrDefault(document) ?? new NotedDocument();
        }
    }

    private void Change(string document, Func<NotedDocument, NotedDocument> change)
    {
        lock (_gate)
        {
            Dictionary<string, NotedDocument> all = Documents();
            NotedDocument before = all.GetValueOrDefault(document) ?? new NotedDocument();
            NotedDocument after = change(before);

            if (after == before)
            {
                return;
            }

            if (after == new NotedDocument())
            {
                all.Remove(document);
            }
            else
            {
                all[document] = after;
            }
        }

        Saves.Save();
    }

    private bool Queue()
    {
        lock (_gate)
        {
            return _store.Queue(Documents());
        }
    }

    private Dictionary<string, NotedDocument> Documents() =>
        _documents ??= new Dictionary<string, NotedDocument>(_store.Load() ?? [], StringComparer.OrdinalIgnoreCase);
}
