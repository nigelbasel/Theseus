namespace Theseus.Model.Projects;

/// <summary>A language whose tests Theseus reads.</summary>
public abstract class TestLanguage
{
    /// <summary>Whether a file is in it, by its name.</summary>
    public abstract bool Writes(string path);

    /// <summary>The tests in a file.</summary>
    public abstract WrittenTests Read(string source);

    /// <summary>The assertions in part of the source that start where <paramref name="starts"/> says, those inside another left out.</summary>
    protected IReadOnlyList<TestAssertion> Assertions(TestCode code, int from, int to, Func<int, int, IEnumerable<int>> starts, Func<int, int> endOf)
    {
        List<TestAssertion> found = [];
        int past = from;

        foreach (int start in starts(from, to).Order())
        {
            if (start >= past)
            {
                past = Math.Min(endOf(start), to);
                found.Add(new TestAssertion(code.Code[start..past]));
            }
        }

        return found;
    }
}
