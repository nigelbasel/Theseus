using Theseus.Model.Domain;
using Theseus.Model.Persistence;
using Theseus.Model.Sessions;

namespace Theseus.Tests.Sessions;

[TestFixture]
public class ResumePointTests
{
    private string _directory = string.Empty;
    private PlanStore _plans = null!;

    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine(Path.GetTempPath(), $"theseus-resume-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_directory);
        _plans = new PlanStore(_directory);
        _plans.Write("job-queue", new SessionPlan(1, "t", "#000000", @"C:\dev", [], null, "2026-08-26T09:00:00", "Carry on."));
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_directory, recursive: true);

    [Test]
    public void ASessionStarted_IsTheOneThePlanResumes()
    {
        new ResumePoint(_plans).Remember("job-queue", "session-2");

        Assert.That(_plans.TryRead("job-queue")!.ResumeSessionId, Is.EqualTo("session-2"));
    }

    [Test]
    public void APlanThatCannotBeWritten_IsSaid_NotThrown()
    {
        using FileStream held = new(_plans.PathFor("job-queue"), FileMode.Open, FileAccess.Read, FileShare.Read);

        Assert.That(new ResumePoint(_plans).Remember("job-queue", "session-2"), Does.Contain("plan file could not be updated"));
    }
}
