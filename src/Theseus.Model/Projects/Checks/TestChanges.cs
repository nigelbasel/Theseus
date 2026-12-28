using System.Text.RegularExpressions;

namespace Theseus.Model.Projects;

/// <summary>
/// A step's test files, before its change and after it. An assertion or a test found unchanged in another place was moved, and
/// is no weakening.
/// </summary>
public sealed partial class TestChanges
{
    private readonly List<(string Path, WrittenTests Before, WrittenTests After)> _files = [];
    private readonly List<string> _notCompared = [];

    /// <summary>Reads the files.</summary>
    /// <param name="changes">Every file of the step's change; one with no test in it is passed over.</param>
    /// <param name="languages">The languages Theseus reads tests in.</param>
    public TestChanges(IReadOnlyList<TestFileChange> changes, IReadOnlyList<ITestLanguage> languages)
    {
        ArgumentNullException.ThrowIfNull(changes);
        ArgumentNullException.ThrowIfNull(languages);

        foreach (TestFileChange change in changes)
        {
            if (languages.FirstOrDefault(language => language.Writes(change.Path)) is { } language)
            {
                WrittenTests before = language.Read(change.Before);
                WrittenTests after = language.Read(change.After);

                if ((before.UnreadBecause ?? after.UnreadBecause) is { } why)
                {
                    if (MayHoldTests(change, before, after))
                    {
                        _notCompared.Add($"{change.Path}: Theseus could not read it ({why})");
                    }

                    continue;
                }

                if (before.Conditional != after.Conditional && MayHoldTests(change, before, after))
                {
                    _notCompared.Add($"{change.Path}: its #if conditions, or what is under them, have changed");
                }

                if (before.Tests.Count > 0 || after.Tests.Count > 0 || IsAmongTests().IsMatch(change.Path))
                {
                    _files.Add((change.Path, before, after));
                }
            }
            else if (change.Before.Length > 0 && IsTestInAnotherLanguage().IsMatch(change.Path))
            {
                _notCompared.Add($"{change.Path}: Theseus reads tests in C#, JavaScript and TypeScript only");
            }
        }
    }

    /// <summary>Compares them.</summary>
    public TestComparison Compare()
    {
        List<TestWeakening> weakenings = [];
        List<string> changed = [];
        List<WrittenTest> newTests = [.. _files.SelectMany(file => file.After.Tests.Where(test => !Has(file.Before, test)))];
        List<string> added = [.. _files.SelectMany(file => Added(file.Before, file.After)).Select(assertion => assertion.Key)];

        SharedStops stops = new([.. _files.Select(file => file.Before)], [.. _files.Select(file => file.After)]);

        foreach ((string path, WrittenTests before, WrittenTests after) in _files)
        {
            foreach (IGrouping<string, WrittenTest> named in before.Tests.GroupBy(test => test.Name))
            {
                WrittenTest was = new([.. named]);

                if (Has(after, was))
                {
                    WrittenTest now = new([.. after.Tests.Where(test => test.Name == was.Name)]);

                    if (now.IsNewlySkipped(was))
                    {
                        weakenings.Add(new TestWeakening(was.Name, "the test is now skipped", path));
                    }

                    CompareAssertions(path, was.Name, was.Assertions, now.Assertions, added, weakenings, changed);
                }
                // A test that ran and is skipped where it was moved to no longer runs; one skipped already lost nothing.
                else if (named.Count(test => !IsMoved(test, newTests)) > 0)
                {
                    weakenings.Add(new TestWeakening(was.Name, "the test was deleted", path));
                }
            }

            if (stops.AreGainedBy(before, after))
            {
                weakenings.Add(new TestWeakening("code its tests share", "it may now skip tests that ran", path));
            }

            CompareAssertions(path, "code its tests share", before.Shared, after.Shared, added, weakenings, changed);
        }

        return new TestComparison(weakenings, changed, _notCompared);
    }

    private static bool IsMoved(WrittenTest was, List<WrittenTest> newTests) =>
        newTests.Where(test => test.IsMovedFrom(was) && !test.IsNewlySkipped(was)).MaxBy(test => test.IsSkipped == was.IsSkipped) is { } moved && newTests.Remove(moved);

    private static void CompareAssertions(string path, string name, IReadOnlyList<TestAssertion> before, IReadOnlyList<TestAssertion> after,
        List<string> added, List<TestWeakening> weakenings, List<string> changed)
    {
        List<TestAssertion> came = Without(after, before);

        foreach (TestAssertion was in Without(before, after))
        {
            if (Replacement(was, came) is { } now)
            {
                came.Remove(now);
                added.Remove(now.Key);

                if (now.IsLooserThan(was))
                {
                    weakenings.Add(new TestWeakening(name, $"an assertion was loosened from `{was.Text}` to `{now.Text}`", path) { Assertion = was.Text });
                }
                else
                {
                    changed.Add($"{path}, {name}: `{was.Text}` became `{now.Text}`");
                }
            }
            else if (!added.Remove(was.Key))
            {
                weakenings.Add(new TestWeakening(name, $"an assertion was deleted: `{was.Text}`", path) { Assertion = was.Text });
            }
        }
    }

    // One about the same thing replaces it; failing that, one that shares a name with it, or one that checks nothing.
    private static TestAssertion? Replacement(TestAssertion was, List<TestAssertion> came) =>
        came.FirstOrDefault(now => now.Subject == was.Subject) ?? came.FirstOrDefault(now => Shares(now, was)) ?? came.FirstOrDefault(now => now.ChecksNothing);

    private static bool Shares(TestAssertion one, TestAssertion other)
    {
        HashSet<string> words = [.. Word().Matches(one.Subject).Select(match => match.Value)];

        return Word().Matches(other.Subject).Any(match => words.Contains(match.Value));
    }

    private static bool Has(WrittenTests file, WrittenTest named) => file.Tests.Any(test => test.Name == named.Name);

    // What a test that may be skipped asserts is not always checked, so nothing can have been moved there.
    private static IEnumerable<TestAssertion> Added(WrittenTests before, WrittenTests after) =>
    [
        .. after.Tests.Where(test => !test.IsSkipped && test.SkippedParts.Count == 0).GroupBy(test => test.Name).SelectMany(named =>
            Without([.. named.SelectMany(test => test.Assertions)], [.. before.Tests.Where(test => test.Name == named.Key).SelectMany(test => test.Assertions)])),
        .. Without(after.Shared, before.Shared),
    ];

    private static List<TestAssertion> Without(IReadOnlyList<TestAssertion> all, IReadOnlyList<TestAssertion> those)
    {
        List<string> left = [.. those.Select(assertion => assertion.Key)];

        return [.. all.Where(assertion => !left.Remove(assertion.Key))];
    }

    // Whatever was not compared is said whenever it may hold tests, so the check never passes over one silently.
    private static bool MayHoldTests(TestFileChange change, WrittenTests before, WrittenTests after) =>
        before.Tests.Count > 0 || after.Tests.Count > 0 || IsAmongTests().IsMatch(change.Path)
        || HasTestWords().IsMatch(change.Before) || HasTestWords().IsMatch(change.After);

    // Code that tests share, such as a base class, has no test of its own; code under test may call something Verify.
    [GeneratedRegex(@"(?:^|[/.])(?:\w*tests?|\w*specs?|\w*should|__tests__|e2e|cy)(?:[/.]|$)", RegexOptions.IgnoreCase)]
    private static partial Regex IsAmongTests();

    [GeneratedRegex(@"\[(?:Test|TestCase|TestMethod|Fact|Theory)\b|\b(?:it|test|describe)\s*\(|\bexpect\s*\(|\bAssert\.")]
    private static partial Regex HasTestWords();

    [GeneratedRegex(@"[A-Za-z_]\w{2,}")]
    private static partial Regex Word();

    [GeneratedRegex(@"(?:^|/)(?:test_[^/]*\.py|[^/]*_test\.(?:py|go|rb|dart|exs?)|[^/]*_spec\.rb|[^/]*Tests?\.(?:java|kt|kts|scala|swift|php|vb|fs|m|mm)|[^/]*Spec\.(?:scala|kt|groovy)|[^/]*\.(?:Tests\.ps1|bats))$|(?:^|/)tests?/(?:.*/)?[^/]*\.(?:py|go|rb|java|kt|rs|php|swift|scala|c|cc|cpp|ex|exs|fs|vb|sh)$", RegexOptions.IgnoreCase)]
    private static partial Regex IsTestInAnotherLanguage();
}
