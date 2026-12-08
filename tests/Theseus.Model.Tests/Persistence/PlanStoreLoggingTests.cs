using Theseus.Model.Diagnostics;
using Theseus.Model.Domain;
using Theseus.Model.Persistence;

namespace Theseus.Tests.Persistence;

/// <summary>
/// A plan Theseus cannot use is said in the log once, not on every refresh: the same text is not parsed or warned about
/// again, and a change to the file is read afresh.
/// </summary>
[TestFixture]
public class PlanStoreLoggingTests
{
    private const string NoPrompt = """{ "cwd": "C:/work", "writtenAt": "2026-12-08T10:00:00Z" }""";
    private const string Usable = """{ "prompt": "Carry on.", "cwd": "C:/work", "writtenAt": "2026-12-08T10:00:00Z" }""";

    private string _directory = string.Empty;
    private PlanStore _store = null!;

    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine(Path.GetTempPath(), $"theseus-plan-log-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(_directory, "plans"));
        TheseusLog.Start(Path.Combine(_directory, "logs"));
        _store = new PlanStore(Path.Combine(_directory, "plans"));
    }

    [TearDown]
    public void TearDown()
    {
        TheseusLog.Stop();
        Directory.Delete(_directory, recursive: true);
    }

    [Test]
    public void AnUnusablePlan_IsWarnedAboutOnce_HoweverOftenItIsRead()
    {
        File.WriteAllText(_store.PathFor("draft"), NoPrompt);

        for (int read = 0; read < 5; read++)
        {
            Assert.That(_store.TryRead("draft"), Is.Null);
        }

        Assert.That(Warnings("draft"), Is.EqualTo(1));
    }

    [Test]
    public void AnUnusablePlanThatChanges_IsReadAfresh_AndOnceUsable_IsUsed()
    {
        File.WriteAllText(_store.PathFor("draft"), NoPrompt);
        _store.TryRead("draft");

        File.WriteAllText(_store.PathFor("draft"), NoPrompt.Replace("10:00", "11:00", StringComparison.Ordinal));
        _store.TryRead("draft");

        File.WriteAllText(_store.PathFor("draft"), Usable);
        SessionPlan? plan = _store.TryRead("draft");

        Assert.That(plan?.Prompt, Is.EqualTo("Carry on."));
        Assert.That(Warnings("draft"), Is.EqualTo(2));
    }

    private int Warnings(string key)
    {
        TheseusLog.Stop();

        List<string> lines = [.. Directory.GetFiles(Path.Combine(_directory, "logs")).SelectMany(File.ReadAllLines)];
        TestContext.Out.WriteLine(string.Join(Environment.NewLine, lines));

        return lines.Count(line => line.Contains($"Plan {key} is missing a prompt", StringComparison.Ordinal));
    }
}
