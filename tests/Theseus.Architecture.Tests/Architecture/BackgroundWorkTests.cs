using System.Text.RegularExpressions;

namespace Theseus.Tests.Architecture;

/// <summary>
/// Background work in the app starts in ShownWork, or in the BusyScope of a job it named, so it always has a name on the
/// busy line. The few places that start it themselves are listed in UnnamedWork.txt, each with its reason, and a place
/// that no longer needs its entry loses it.
/// </summary>
public sealed partial class BackgroundWorkTests
{
    private const string Allowed = "tests/Theseus.Architecture.Tests/Architecture/UnnamedWork.txt";

    private readonly SourceTree _source = new();

    [Test]
    public void BackgroundWork_StartsOnlyWhereItIsNamed_OrIsListedWithItsReason()
    {
        Dictionary<string, int> found = Directory.EnumerateFiles(_source.App, "*.cs", SearchOption.AllDirectories)
            .Where(path => Path.GetFileName(path) is not ("ShownWork.cs" or "BusyScope.cs"))
            .Select(path => (Name: Path.GetRelativePath(_source.Root, path).Replace('\\', '/'), Count: Starts(File.ReadAllText(path))))
            .Where(file => file.Count > 0 && !file.Name.Contains("/obj/", StringComparison.Ordinal) && !file.Name.Contains("/bin/", StringComparison.Ordinal))
            .ToDictionary(file => file.Name, file => file.Count, StringComparer.Ordinal);
        Dictionary<string, int> listed = Listed();

        Assert.That(found, Is.EquivalentTo(listed), $"start it with ShownWork, or give it its reason in {Allowed}");
    }

    [TestCase("Task.Run(work);", 1)]
    [TestCase("_ = System.Threading.Tasks.Task.Run(work);", 1)]
    [TestCase("Task.Factory.StartNew(work);", 1)]
    [TestCase("ThreadPool.QueueUserWorkItem(_ => work());", 1)]
    [TestCase("new Thread(work).Start();", 1)]
    [TestCase("_sweep = new Timer(_ => work(), null, first, every);", 1)]
    [TestCase("Timer sweep = new(_ => work(), null, first, every);", 1)]
    [TestCase("// Task.Run(work) in a comment", 0)]
    [TestCase("DispatcherTimer timer = new() { Interval = every };", 0)]
    [TestCase("shell.BusyLine.Work.Run(\"Reading…\", work);", 0)]
    public void TheCount_SeesEachWayToStartIt(string line, int starts) => Assert.That(Starts(line), Is.EqualTo(starts));

    private static int Starts(string code) => code.Split('\n').Where(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal)).Sum(line => Start().Count(line));

    private Dictionary<string, int> Listed()
    {
        Dictionary<string, int> listed = new(StringComparer.Ordinal);

        foreach (string line in File.ReadAllLines(Path.Combine(_source.Root, Allowed)).Where(line => line.Length > 0 && line[0] != '#'))
        {
            string[] parts = line.Split('|', StringSplitOptions.TrimEntries);
            Assert.That(parts, Has.Length.EqualTo(3).And.All.Not.Empty, $"'{line}' is not a file, a count and a reason");
            listed.Add(parts[0], int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture));
        }

        return listed;
    }

    [GeneratedRegex(@"\bTask\.Run\(|\bTask\.Factory\.StartNew\b|\bThreadPool\.(Unsafe)?QueueUserWorkItem\b|\bnew (System\.Threading\.)?(Thread|Timer|PeriodicTimer)\(|(?<![\w.])(Thread|Timer|PeriodicTimer) \w+ = new\(")]
    private static partial Regex Start();
}
