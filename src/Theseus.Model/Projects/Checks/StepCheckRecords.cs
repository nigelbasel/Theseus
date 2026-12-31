using Theseus.Model.Persistence;

namespace Theseus.Model.Projects;

/// <summary>
/// A coding step's records of review and tests, in its folder of the project home: <c>checks.jsonl</c>, one line per
/// finished pass, and <c>checks-pass.json</c>, the pass under way until both its halves have reported.
/// </summary>
public sealed class StepCheckRecords
{
    /// <summary>The file of finished passes.</summary>
    public const string PassesFile = "checks.jsonl";

    /// <summary>The file of the pass under way.</summary>
    public const string CurrentFile = "checks-pass.json";

    /// <summary>The file of the accepted spec a review compares with.</summary>
    public const string AcceptedSpecFile = "accepted-spec.md";

    /// <summary>The file of what comparing the tests found, as a reviewer reads it.</summary>
    public const string ComparedTestsFile = "compared-tests.md";

    private readonly string _acceptedSpec;
    private readonly string _comparedTests;
    private readonly JsonLinesLog<CheckPass> _passes;
    private readonly JsonDocumentStore<PassInProgress> _current;
    private readonly Lock _gate = new();

    /// <summary>Opens the records in a step's folder.</summary>
    /// <param name="folder">The step's folder, <c>work\&lt;slug&gt;</c> in its project home.</param>
    public StepCheckRecords(string folder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);

        _acceptedSpec = Path.Combine(folder, AcceptedSpecFile);
        _comparedTests = Path.Combine(folder, ComparedTestsFile);
        _passes = new JsonLinesLog<CheckPass>(Path.Combine(folder, PassesFile));
        _current = new JsonDocumentStore<PassInProgress>(Path.Combine(folder, CurrentFile), "the pass of review and tests under way",
            StoreFailureMode.Defaults);
    }

    /// <summary>The passes so far, and the one under way.</summary>
    public CheckHistory Read()
    {
        lock (_gate)
        {
            PassInProgress? current = _current.Load();

            return new CheckHistory(_passes.Read(), Under())
            {
                LetRunOnAfter = current?.LetRunOnAfter ?? 0,
                ClosedBecause = current?.Closed,
                IsUntold = current?.IsUntold == true,
                HandedToLeadAfter = current is { Pass: 0 } ? current.HandedToLeadAfter : 0,
                OwnerAskedBecause = current is { Pass: 0 } ? current.OwnerAsked : null,
                Unfinished = current is { Closed: not null } closed ? closed : null,
            };
        }
    }

    /// <summary>
    /// The owner lets a step that gave up go on: it no longer counts as given up until a later pass does not
    /// settle either. Nothing changes while a pass is under way.
    /// </summary>
    public void LetRunOn()
    {
        lock (_gate)
        {
            if (Under() is null)
            {
                _current.Save(NoneUnderWay() with { LetRunOnAfter = _passes.Read().Count });
            }
        }
    }

    /// <summary>Starts a pass: the one after the last, unless one is already under way, which is kept and no longer stalled.</summary>
    public CheckHistory Begin()
    {
        lock (_gate)
        {
            IReadOnlyList<CheckPass> passes = _passes.Read();

            if (Under() is not { } under)
            {
                _current.Save(new PassInProgress(passes.Count + 1));
            }
            else if (under.Stalled is not null)
            {
                _current.Save(under with { Stalled = null });
            }

            return new CheckHistory(passes, Under());
        }
    }

    /// <summary>Puts the accepted spec where the reviewer can read it; the file's path.</summary>
    public string KeepSpec(string text)
    {
        AtomicFile.WriteAllText(_acceptedSpec, text, keepsReplaced: false);

        return _acceptedSpec;
    }

    /// <summary>Puts what comparing the tests found where the reviewer can read it; the file's path.</summary>
    public string KeepComparedTests(string text)
    {
        AtomicFile.WriteAllText(_comparedTests, text, keepsReplaced: false);

        return _comparedTests;
    }

    /// <summary>Keeps what comparing the step's test files found with the pass under way, for the reviewer's half; the pass as it now stands.</summary>
    public CheckHistory Compared(TestComparison compared)
    {
        ArgumentNullException.ThrowIfNull(compared);

        lock (_gate)
        {
            CheckHistory before = new(_passes.Read());

            if (Under() is { } under)
            {
                _current.Save(under with { ComparedTests = compared.In(under.Pass, before) });
            }

            return before with { Current = Under() };
        }
    }

    /// <summary>Marks the pass under way as stalled: a card of it could not be made or started, for this reason.</summary>
    public void Stall(string why)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(why);

        lock (_gate)
        {
            if (Under() is { } under)
            {
                _current.Save(under with { Stalled = why });
            }
        }
    }

    /// <summary>Drops the pass under way, with any half it has, so the step has none under way; the finished passes stay.</summary>
    public void Clear()
    {
        lock (_gate)
        {
            _current.Save(NoneUnderWay());
        }
    }

    /// <summary>Checks that did not settle are the project's lead's to decide on. Nothing changes while a pass is under way.</summary>
    public void HandToLead()
    {
        lock (_gate)
        {
            if (Under() is null)
            {
                _current.Save((_current.Load() ?? new PassInProgress(0)) with { HandedToLeadAfter = _passes.Read().Count });
            }
        }
    }

    /// <summary>The project's lead asks the owner to decide about checks that did not settle, saying why. Nothing changes while a pass is under way.</summary>
    public void AskOwner(string why)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(why);

        lock (_gate)
        {
            if (Under() is null)
            {
                _current.Save((_current.Load() ?? new PassInProgress(0)) with { OwnerAsked = why.Trim() });
            }
        }
    }

    /// <summary>The owner answered what the project's lead asked him, so the checks are the lead's to decide on again.</summary>
    public void OwnerAnswered()
    {
        lock (_gate)
        {
            if (Under() is null && _current.Load() is { OwnerAsked: not null } current)
            {
                _current.Save(current with { OwnerAsked = null });
            }
        }
    }

    /// <summary>The last finished pass has been acted on.</summary>
    public void Told()
    {
        lock (_gate)
        {
            if (_current.Load() is { IsUntold: true } current)
            {
                _current.Save(current with { IsUntold = false });
            }
        }
    }

    /// <summary>Closes checks that have not settled, since the step's work is over: none is under way until a pass is begun again. A half already in is kept.</summary>
    public void Close(string why)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(why);

        lock (_gate)
        {
            _current.Save((Under() ?? new PassInProgress(0)) with { Pass = 0, Stalled = null, Closed = why });
        }
    }

    /// <summary>Records the reviewer's half of the pass under way; the pass, once both halves are in, else null.</summary>
    public CheckPass? Review(ReviewHalf review)
    {
        ArgumentNullException.ThrowIfNull(review);

        return Take(current => current with
        {
            Review = current.ComparedTests is { } compared ? compared.Into(review, new CheckHistory(_passes.Read())) : review,
        });
    }

    /// <summary>Records the tester's half of the pass under way; the pass, once both halves are in, else null.</summary>
    public CheckPass? Tests(TestsHalf tests)
    {
        ArgumentNullException.ThrowIfNull(tests);

        return Take(current => current with { Tests = tests });
    }

    private CheckPass? Take(Func<PassInProgress, PassInProgress> fill)
    {
        lock (_gate)
        {
            PassInProgress current = fill(Under() ?? NoneUnderWay() with { Pass = _passes.Read().Count + 1 });

            if (current.Finished is not { } finished)
            {
                _current.Save(current);

                return null;
            }

            _passes.Append(finished);
            _current.Save(new PassInProgress(0) { IsUntold = true });

            return finished;
        }
    }

    // Dropping what else the file holds never drops that a result is still to be told.
    private PassInProgress NoneUnderWay() => new(0) { IsUntold = _current.Load()?.IsUntold == true };

    // A pass numbered 0 is the file's way of saying none is under way, since the store keeps a document rather than deleting it.
    private PassInProgress? Under() => _current.Load() is { Pass: > 0 } current ? current : null;
}
