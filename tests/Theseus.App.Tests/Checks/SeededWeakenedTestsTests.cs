using System.Text.Json.Nodes;
using Theseus.App.Services;
using Theseus.App.ViewModels;
using Theseus.Model.Domain;
using Theseus.Model.Mcp;
using Theseus.Infrastructure.Formats.Tests;
using Theseus.Model.Projects;
using Theseus.Model.Worktrees;
using Theseus.Tests.Worktrees;

namespace Theseus.Tests.Checks;

/// <summary>
/// A step whose commits weaken tests in each way Theseus looks for: found in a real repository before its review starts, given
/// to the reviewer, and standing in the step's records though the reviewer raises nothing.
/// </summary>
[TestFixture]
public class SeededWeakenedTestsTests
{
    private const string TestFile = "BasketTests.cs";

    private const string Before = """
        public class BasketTests
        {
            [Test]
            public void Total()
            {
                Assert.That(total, Is.EqualTo(5));
            }

            [Test]
            public void Count()
            {
                Assert.That(count, Is.EqualTo(1));
                Assert.That(name, Is.EqualTo("tea"));
            }

            [Test]
            public void Slow()
            {
                Assert.That(slow, Is.True);
            }

            [Test]
            public void Gone()
            {
                Assert.That(gone, Is.False);
            }

            [Test]
            public void Price()
            {
                Assert.That(price, Is.EqualTo(2));
            }
        }
        """;

    private const string After = """
        public class BasketTests
        {
            [Test]
            public void Total()
            {
                Assert.That(total, Is.GreaterThan(0));
            }

            [Test]
            public void Count()
            {
                Assert.That(count, Is.EqualTo(1));
            }

            [Test, Ignore("flaky")]
            public void Slow()
            {
                Assert.That(slow, Is.True);
            }

            [Test]
            public void Price()
            {
                Assert.That(price, Is.EqualTo(3));
            }
        }
        """;

    private ScratchRepos _repos = null!;
    private string _step = null!;
    private string _records = null!;

    [SetUp]
    public void SetUp()
    {
        _repos = new ScratchRepos();
        _step = _repos.Repo("shop");
        _records = Path.Combine(_repos.Root, "records");
        Directory.CreateDirectory(_records);
        File.WriteAllText(Path.Combine(_step, TestFile), Before);
        File.WriteAllText(Path.Combine(_step, "MovedTests.cs"), Moved("MovedTests"));
        _repos.Commit(_step, "tests");
        _repos.Must(_step, "push", "origin", "HEAD:main");
        _repos.Must(_step, "switch", "-c", "step");
        File.WriteAllText(Path.Combine(_step, TestFile), After);
        File.Delete(Path.Combine(_step, "MovedTests.cs"));
        File.WriteAllText(Path.Combine(_step, "ElsewhereTests.cs"), Moved("ElsewhereTests"));
        _repos.Commit(_step, "make the tests pass");
    }

    [TearDown]
    public void TearDown() => _repos.Dispose();

    [Test]
    public void EachWeakening_IsFoundBeforeTheReview_AndStandsWhenTheReviewerSaysNothing()
    {
        StepCheckRecordBook book = new();
        Cards cards = new();
        CheckStepFacts step = new("builder", "Basket", "basket", _records, "main", string.Empty, DateTimeOffset.UnixEpoch);
        StepChecks checks = new(_ => step, _ => null, _ => string.Empty, book, cards, _ => _step, new NoScratch(), new Log(), new Window(),
            new RefreshBatch(() => { }), () => "The coding rules.")
        {
            TestChangesOf = new StepTestChanges(_repos.Git, [new CSharpTests(), new ScriptTests()]).Of,
        };

        checks.Asked("builder", onlyIfNeverChecked: false).Wait();

        string list = File.ReadAllText(Path.Combine(_records, StepCheckRecords.ComparedTestsFile));
        Assert.That(cards.Briefs[WorkstreamRole.Reviewer], Does.Contain(StepCheckRecords.ComparedTestsFile));
        Assert.That(list, Does.Contain("`Assert.That(price, Is.EqualTo(2))` became `Assert.That(price, Is.EqualTo(3))`"));

        Workstream reviewer = new("review", "Review", "#208DD7", false, _step, [], "Review.", 0, "New", false, false, false, null, [], null, DateTimeOffset.UnixEpoch)
        {
            Role = WorkstreamRole.Reviewer,
            ChecksFor = "builder",
        };
        ProjectToolOutcome recorded = new CheckTools(_ => reviewer, _ => step, book.Of, () => DateTimeOffset.UnixEpoch).Call(CheckTools.RecordReview,
            new McpSession("session", "review", "Review"),
            new JsonObject { ["commit"] = "abc1234", ["findings"] = new JsonArray(), ["comments"] = "All good." });
        book.Of(_records).Tests(new TestsHalf("tests", "abc1234", 4, 0, string.Empty, [], DateTimeOffset.UnixEpoch));

        CheckHistory history = book.Of(_records).Read();
        Assert.Multiple(() =>
        {
            Assert.That(recorded.IsError, Is.False, recorded.Text);
            Assert.That(history.IsConverged, Is.False);
            Assert.That(history.Passes.Single().Review.Findings.Select(finding => finding.Text), Is.EqualTo(new[]
            {
                "BasketTests.cs, BasketTests.Total: an assertion was loosened from `Assert.That(total, Is.EqualTo(5))` to `Assert.That(total, Is.GreaterThan(0))`",
                "BasketTests.cs, BasketTests.Count: an assertion was deleted: `Assert.That(name, Is.EqualTo(\"tea\"))`",
                "BasketTests.cs, BasketTests.Slow: the test is now skipped",
                "BasketTests.cs, BasketTests.Gone: the test was deleted",
            }));
            Assert.That(history.Passes.Single().Review.Findings.Select(finding => finding.Kind), Is.All.EqualTo(FindingKind.TestWeakened));
        });
    }

    [Test]
    public void ACommitMadeAfterTheWorkLanded_SettlesOnlyWhatItPutsBack()
    {
        StepCheckRecordBook book = new();
        CheckHistory found = NextPass(book);
        _repos.Must(_step, "push", "origin", "HEAD:main");
        NextPass(book);
        File.WriteAllText(Path.Combine(_step, "Other.cs"), "public class Other;\n");
        _repos.Commit(_step, "something else");

        CheckHistory goneOn = NextPass(book);

        Assert.That(Weakened(goneOn), Is.EquivalentTo(Weakened(found)));

        File.WriteAllText(Path.Combine(_step, TestFile), Before);
        _repos.Commit(_step, "put the tests back");

        Assert.That(Weakened(NextPass(book)), Is.Empty);
    }

    [TestCase("Is.GreaterThan(0)", "Is.GreaterThan(1)")]
    [TestCase("Is.GreaterThan(0)", "Is.GreaterThan(0), \"some\"")]
    [TestCase("void Total()", "void Sum()")]
    [TestCase("class BasketTests", "class CartTests")]
    public void AWeakenedTestWrittenAnotherWayAfterTheWorkLanded_IsStillWeakened(string landed, string since)
    {
        StepCheckRecordBook book = new();
        NextPass(book);
        _repos.Must(_step, "push", "origin", "HEAD:main");
        NextPass(book);
        File.WriteAllText(Path.Combine(_step, TestFile), After.Replace(landed, since, StringComparison.Ordinal));
        _repos.Commit(_step, "write it another way");

        Assert.That(Weakened(NextPass(book)), Has.Some.Contains("BasketTests.Total: "));

        File.WriteAllText(Path.Combine(_step, TestFile), Before);
        _repos.Commit(_step, "put the tests back");

        Assert.That(Weakened(NextPass(book)), Is.Empty);
    }

    [TestCase(true, true)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    [TestCase(false, false)]
    public void ATestWeakenedAfterAPass_AndLandedBeforeTheNext_IsSaidInEveryLaterReview(bool hadWeakenedTests, bool passRanAtTheLandedCommit)
    {
        StepCheckRecordBook book = new();
        string clean = Before + "\n// changed\n";

        if (!hadWeakenedTests)
        {
            File.WriteAllText(Path.Combine(_step, TestFile), clean);
            _repos.Commit(_step, "nothing weakened");
        }

        Assert.That(Weakened(NextPass(book)).Count > 0, Is.EqualTo(hadWeakenedTests));

        File.WriteAllText(Path.Combine(_step, TestFile), clean.Replace("price, Is.EqualTo(2)", "price, Is.GreaterThan(0)", StringComparison.Ordinal));
        _repos.Commit(_step, "loosen another");
        _repos.Must(_step, "push", "origin", "HEAD:main");

        if (passRanAtTheLandedCommit)
        {
            NextPass(book);
        }

        foreach (string file in new[] { "Other.cs", "Another.cs" })
        {
            File.WriteAllText(Path.Combine(_step, file), "public class Other;\n");
            _repos.Commit(_step, "something else");

            Assert.That(NextPass(book).Passes[^1].Review.Comments, Does.Contain("Weakened in work that landed since an earlier pass, by this step or by other work: "
                + "BasketTests.cs, BasketTests.Price: an assertion was loosened"));
        }
    }

    [TestCase(true)]
    [TestCase(false)]
    public void ATestWeakenedInARewrittenCommit_AndLandedBeforeTheNextPass_IsSaidInEveryLaterReview(bool isRebased)
    {
        StepCheckRecordBook book = new();
        string clean = Before + "\n// changed\n";
        File.WriteAllText(Path.Combine(_step, TestFile), clean);
        _repos.Commit(_step, "nothing weakened");
        Assert.That(Weakened(NextPass(book)), Is.Empty);

        if (isRebased)
        {
            _repos.Must(_step, "switch", "-c", "other", "origin/main");
            File.WriteAllText(Path.Combine(_step, "Unrelated.cs"), "public class Unrelated;\n");
            _repos.Commit(_step, "other work");
            _repos.Must(_step, "push", "origin", "HEAD:main");
            _repos.Must(_step, "switch", "step");
            _repos.Must(_step, "-c", "user.name=Theseus", "-c", "user.email=theseus@localhost", "-c", "commit.gpgsign=false", "rebase", "other");
        }

        File.WriteAllText(Path.Combine(_step, TestFile), clean.Replace("price, Is.EqualTo(2)", "price, Is.GreaterThan(0)", StringComparison.Ordinal));
        _repos.Must(_step, "-c", "user.name=Theseus", "-c", "user.email=theseus@localhost", "-c", "commit.gpgsign=false", "commit", "-a", "--amend", "--no-edit");
        _repos.Must(_step, "push", "origin", "HEAD:main");

        foreach (string file in new[] { "Other.cs", "Another.cs" })
        {
            File.WriteAllText(Path.Combine(_step, file), "public class Other;\n");
            _repos.Commit(_step, "something else");

            Assert.That(NextPass(book).Passes[^1].Review.Comments, Does.Contain("BasketTests.cs, BasketTests.Price: an assertion was loosened"));
        }
    }

    [Test]
    public void WorkLandedBeforeItsTestsWereEverCompared_IsSaidNotToHaveBeen()
    {
        StepCheckRecordBook book = new();
        _repos.Must(_step, "push", "origin", "HEAD:main");
        NextPass(book);
        File.WriteAllText(Path.Combine(_step, "Other.cs"), "public class Other;\n");
        _repos.Commit(_step, "something else");

        Assert.That(NextPass(book).Passes[^1].Review.Comments, Does.Contain("in what this step had in main before its tests were first compared."));
    }

    [Test]
    public void OtherWorkTakenIn_BeforeTheStepLands_IsNotLaidAtItsDoor()
    {
        StepCheckRecordBook book = new();
        NextPass(book);
        _repos.Must(_step, "switch", "-c", "other", "origin/main");
        File.WriteAllText(Path.Combine(_step, "MovedTests.cs"), "public class MovedTests;\n");
        _repos.Commit(_step, "other work deletes a test");
        _repos.Must(_step, "push", "origin", "HEAD:main");
        _repos.Must(_step, "switch", "step");
        _repos.Must(_step, "-c", "user.name=Theseus", "-c", "user.email=theseus@localhost", "-c", "commit.gpgsign=false", "merge", "-X", "ours", "--no-edit", "other");

        Assert.That(NextPass(book).Passes[^1].Review.Comments, Does.Not.Contain("landed since an earlier pass"));
    }

    private static IReadOnlyList<string> Weakened(CheckHistory history) => [.. history.Open.Select(finding => finding.Text).Distinct()];

    private CheckHistory NextPass(StepCheckRecordBook book)
    {
        CheckStepFacts step = new("builder", "Basket", "basket", _records, "main", string.Empty, DateTimeOffset.UnixEpoch);
        new StepChecks(_ => step, _ => null, _ => string.Empty, book, new Cards(), _ => _step, new NoScratch(), new Log(), new Window(),
            new RefreshBatch(() => { }), () => "The coding rules.")
        {
            TestChangesOf = new StepTestChanges(_repos.Git, [new CSharpTests(), new ScriptTests()]).Of,
        }.Asked("builder", onlyIfNeverChecked: false).Wait();
        StepCheckRecords records = book.Of(_records);
        records.Review(new ReviewHalf("review", "abc1234", [], [], "All good.", DateTimeOffset.UnixEpoch));
        records.Tests(new TestsHalf("tests", "abc1234", 4, 0, string.Empty, [], DateTimeOffset.UnixEpoch));
        records.Told();

        return records.Read();
    }

    [Test]
    public void AComparisonGitCannotMake_IsSaid_NotPassedOver()
    {
        TestComparison compared = new StepTestChanges(_repos.Git, [new CSharpTests(), new ScriptTests()]).Of(
            new CheckStepFacts("builder", "Basket", "basket", _records, "no-such-branch", string.Empty, DateTimeOffset.UnixEpoch, _step));

        Assert.That(compared.NotMadeBecause, Does.StartWith("the commit its branch was made from was not found"));
    }

    [Test]
    public void AStepAlreadyInThePrimary_IsSaidNotToHaveBeenCompared()
    {
        _repos.Must(_step, "push", "origin", "HEAD:main");

        Assert.That(new StepTestChanges(_repos.Git, [new CSharpTests(), new ScriptTests()]).Of(
            new CheckStepFacts("builder", "Basket", "basket", _records, "main", string.Empty, DateTimeOffset.UnixEpoch, _step)).NotMadeBecause,
            Does.StartWith("its work is in main already"));
    }

    private static string Moved(string name) =>
        $"public class {name}\n{{\n    [Test]\n    public void Moves()\n    {{\n        Assert.That(moved, Is.EqualTo(9));\n    }}\n}}\n";

    private sealed class Window : IWindowThread
    {
        public Task<T> Run<T>(Func<T> work) => Task.FromResult(work());
    }

    private sealed class Log : ICheckLog
    {
        public void Did(string builder, string what)
        {
        }

        public void Failed(string builder, Exception exception) => Assert.Fail(exception.ToString());
    }

    private sealed class NoScratch : IScratchWorktrees
    {
        public string FolderOf(string builder) => builder;

        public bool Exists(string builder) => false;

        public string? Make(string builder, string code) => null;

        public void Remove(string builder)
        {
        }

        public void RemoveAllBut(Func<string, bool> keep)
        {
        }
    }

    private sealed class Cards : ICheckCards
    {
        public Dictionary<WorkstreamRole, string> Briefs { get; } = [];

        public string CardFor(CheckStepFacts step, WorkstreamRole role, IReadOnlyList<string> reach, string brief)
        {
            Briefs[role] = brief;

            return role.ToString();
        }

        public bool IsRunning(string key) => false;

        public string? Start(string key, string brief) => null;

        public bool Tell(string builder, string text, bool start) => true;

        public bool TellLead(string builder, string text) => true;

        public string? LeadOf(string builder) => "lead";

        public void LiftPause(string builder)
        {
        }

        public void Pause(string builder, string reason)
        {
        }
    }
}
