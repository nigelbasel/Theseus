using Theseus.Model.Duties;

namespace Theseus.Tests.Duties;

/// <summary>The project file's duty lines, and whether a project has the ones it should.</summary>
[TestFixture]
public class ProjectDutyLinesTests
{
    private const string Text = "### Objective 2.2: A runner\n\n**Duty:** a\n\n### Objective 2.3: A queue\n\n**Duty:** b\n**Duty:** c\n";

    [Test]
    public void TheSameLinesUnderTheSameObjectives_AreAsTheyShouldBe() =>
        Assert.That(ProjectDutyLines.AreAs(Text, new Dictionary<string, IReadOnlyList<string>> { ["2.2"] = ["**Duty:** a"], ["2.3"] = ["**Duty:** b", "**Duty:** c"] }));

    [TestCase("2.2", "**Duty:** b")]
    [TestCase("2.3", "**Duty:** a")]
    public void ALineChanged_OrUnderAnotherObjective_IsNot(string objective, string line) =>
        Assert.That(ProjectDutyLines.AreAs("### Objective 2.2: A runner\n\n**Duty:** a\n", new Dictionary<string, IReadOnlyList<string>> { [objective] = [line] }), Is.False);

    [Test]
    public void ALineNoDutyHasNow_IsNot() =>
        Assert.That(ProjectDutyLines.AreAs(Text, new Dictionary<string, IReadOnlyList<string>> { ["2.2"] = ["**Duty:** a"] }), Is.False);

    [Test]
    public void Line_NamesTheCardTheDutyItsCadenceAndItsInstruction()
    {
        Duty duty = new Duty("d-00000001", "card", "Queue runner", "keep the queue running\nmore", DutyCadence.Every(TimeSpan.FromMinutes(20)),
            DutyEnd.Never, null, DateTimeOffset.UnixEpoch, new DutyRunState(DateTimeOffset.UnixEpoch));

        Assert.That(ProjectDutyLines.Line(duty, "NDC bug triage"),
            Is.EqualTo("**Duty:** NDC bug triage · Queue runner · every 20 min · keep the queue running"));
    }
}
