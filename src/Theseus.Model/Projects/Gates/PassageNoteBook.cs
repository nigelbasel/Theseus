using System.Text.Json;
using Theseus.Model.Persistence;

namespace Theseus.Model.Projects;

/// <summary>
/// The owner's notes on passages of reports and specs, by document: those not sent yet, kept until their version is replaced, and
/// those last sent, which the next version is marked with.
/// </summary>
public sealed class PassageNoteBook(string path, StoreHealth? health = null)
{
    private readonly JsonDocumentStore<Dictionary<string, NotedDocument>> _store = new(path, "your notes on documents", StoreFailureMode.ReadOnly, health,
        options: JsonSerializerOptions.Default);

    private readonly object _gate = new();
    private Dictionary<string, NotedDocument>? _documents;

    /// <summary>The notes not sent yet on this version of a document.</summary>
    public IReadOnlyList<PassageNote> Unsent(string document, string version) =>
        Of(document).Unsent is { } unsent && unsent.Version == version ? unsent.Notes : [];

    /// <summary>The notes not sent yet, and the version they were made on; null when there are none.</summary>
    public NotedVersion? LastMade(string document) => Of(document).Unsent;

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

            _store.Save(all);
        }
    }

    private Dictionary<string, NotedDocument> Documents() =>
        _documents ??= new Dictionary<string, NotedDocument>(_store.Load() ?? [], StringComparer.OrdinalIgnoreCase);
}
