using Theseus.Model.Projects;
using Theseus.Model.Projects.UseCases;
using static Theseus.Tests.Projects.Checks.CheckPasses;

namespace Theseus.Tests.Projects.Checks;

/// <summary>Review and tests that do not settle go to the project's lead, and reach the owner only when the lead asks him.</summary>
[TestFixture]
public class UnsettledChecksGoToTheLeadTests
{
    private const string Sticking = "Name the class for what it does.";

    private string _folder = null!;
    private FakeCheckCards _cards = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Directory.CreateTempSubdirectory("theseus-unsettled-to-lead-").FullName;
        _cards = new FakeCheckCards();
        _cards.Running.Add("lead");
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    private CheckStepFacts Step => new("builder", "Build the login", "login", _folder, "nigel/theseus", string.Empty, DateTimeOffset.UnixEpoch);

    private StepCheckRecords Records => new(_folder);

    private LeadSettlesChecks Lead => new(_cards, folder => new StepCheckRecords(folder));

    private void GiveUp()
    {
        for (int pass = 1; pass <= CheckHistory.PassLimit; pass++)
        {
            StepCheckRecords records = Records;
            records.Begin();
            records.Review(Review([Finding($"{pass}.1", text: Sticking)]));
            records.Tests(TestRun());
            new StepCheckEnd(_cards, folder => new StepCheckRecords(folder)).Run(Step);
        }
    }

    [Test]
    public void ChecksThatDoNotSettle_WakeTheLead_WithWhatWasLastFound_AndAskTheOwnerNothing()
    {
        GiveUp();

        Assert.Multiple(() =>
        {
            Assert.That(_cards.ToldLead.Single().Text, Does.Contain("Build the login").And.Contain(Sticking).And.Contain("settle_checks"));
            Assert.That(Records.Read().IsWithLead, Is.True);
            Assert.That(Records.Read().HasGivenUp, Is.True);
            Assert.That(_cards.Told[^1].Text, Does.Contain("lead"), "the builder is told who decides");
        });
    }

    [Test]
    public void ChecksThatDoNotSettle_InAProjectWithNoLead_AskTheOwner()
    {
        _cards.HasLead = false;

        GiveUp();

        Assert.That((Records.Read().HasGivenUp, Records.Read().IsWithLead), Is.EqualTo((true, false)));
    }

    [Test]
    public void ChecksThatDoNotSettle_WhileTheLeadIsNotRunning_AskTheOwner()
    {
        _cards.Running.Clear();

        GiveUp();

        Assert.That((Records.Read().HasGivenUp, Records.Read().IsWithLead), Is.EqualTo((true, false)), "a lead that is not running would never see it");
    }

    [Test]
    public void ChecksThatDoNotSettle_OnTheLeadsOwnCard_AskTheOwner()
    {
        _cards.LeadKey = "builder";
        _cards.Running.Add("builder");

        GiveUp();

        Assert.That(Records.Read().IsWithLead, Is.False, "a card does not settle its own checks");
    }

    [Test]
    public void TheLeadAskingForTheOwnersDecision_ShowsHimTheBanner_SayingWhyInTheLeadsWords()
    {
        GiveUp();

        Lead.Run(Step, LeadChecksChoice.AskOwner, "Only you can say whether the login may keep its old name.");

        CheckHistory history = Records.Read();
        Assert.Multiple(() =>
        {
            Assert.That((history.HasGivenUp, history.IsWithLead), Is.EqualTo((true, false)));
            Assert.That(new UnsettledChecks(history, CommitsSince: null).Text, Does.Contain("Only you can say whether the login may keep its old name."));
            Assert.That(_cards.PausesLifted, Is.Empty, "the card stays paused for his decision");
        });
    }

    [Test]
    public void TheLeadAskingForTheOwnersDecision_ByAPlanNumber_IsRefused_WhileANoteToTheCardMayHoldOne()
    {
        GiveUp();

        Assert.Multiple(() =>
        {
            Assert.That(Lead.WhyNot(Step, "lead", LeadChecksChoice.AskOwner, "Criterion 2 needs your decision."), Does.Contain("title"));
            Assert.That(Lead.WhyNot(Step, "lead", LeadChecksChoice.SendBack, "Finish criterion 2."), Is.Null);
        });
    }

    [Test]
    public void TheLeadSendingTheCardBack_EndsItsPause_AndGivesItTheNote()
    {
        GiveUp();

        Lead.Run(Step, LeadChecksChoice.SendBack, "Rename it LoginAttempt.");

        Assert.Multiple(() =>
        {
            Assert.That(_cards.PausesLifted, Is.EqualTo(new[] { "builder" }));
            Assert.That(_cards.Told[^1], Is.EqualTo(("builder", _cards.Told[^1].Text, true)));
            Assert.That(_cards.Told[^1].Text, Does.Contain("Rename it LoginAttempt.").And.Contain("now_at(\"review\""));
            Assert.That(Records.Read().HasGivenUp, Is.False, "another pass runs before it is given up again");
        });
    }

    [Test]
    public void TheLeadSendingTheCardBack_WhenTheNoteReachesNoSession_ChangesNothing()
    {
        GiveUp();
        _cards.Unreachable.Add("builder");

        LeadSettlement settled = Lead.Run(Step, LeadChecksChoice.SendBack, "Rename it LoginAttempt.");

        Assert.Multiple(() =>
        {
            Assert.That(settled.IsRefused, Is.True);
            Assert.That(settled.Text, Does.Contain("could not be given"));
            Assert.That(Records.Read().IsWithLead, Is.True, "the step still waits on the lead");
            Assert.That(_cards.Paused[^1], Is.EqualTo(("builder", $"Review and tests did not settle after 5 passes: {Sticking}")), "its pause is put back");
        });
    }

    [Test]
    public void TheLeadRunningTheChecksAgain_EndsThePause_SoAnotherPassCanRun()
    {
        GiveUp();

        Lead.Run(Step, LeadChecksChoice.RunAgain, string.Empty);

        Assert.Multiple(() =>
        {
            Assert.That(_cards.PausesLifted, Is.EqualTo(new[] { "builder" }));
            Assert.That(Records.Read().HasGivenUp, Is.False);
        });
    }

    [Test]
    public void TheLead_CannotSettleChecksThatHaveNotStopped()
    {
        StepCheckRecords records = Records;
        records.Begin();
        records.Review(Review([Finding("1.1", text: Sticking)]));
        records.Tests(TestRun());
        new StepCheckEnd(_cards, folder => new StepCheckRecords(folder)).Run(Step);

        Assert.That(Lead.WhyNot(Step, "lead", LeadChecksChoice.RunAgain, string.Empty), Is.Not.Null);
    }

    [Test]
    public void OnlyTheProjectsLead_SettlesItsChecks()
    {
        GiveUp();

        Assert.Multiple(() =>
        {
            Assert.That(Lead.WhyNot(Step, "builder", LeadChecksChoice.RunAgain, string.Empty), Does.StartWith("Only the lead"));
            Assert.That(Lead.WhyNot(Step, "lead", LeadChecksChoice.RunAgain, string.Empty), Is.Null);
        });
    }

    [TestCase(LeadChecksChoice.SendBack)]
    [TestCase(LeadChecksChoice.AskOwner)]
    public void TheLead_MustSayWhy_WhenItSendsTheCardBackOrAsksTheOwner(LeadChecksChoice choice)
    {
        GiveUp();

        Assert.That(Lead.WhyNot(Step, "lead", choice, " "), Is.Not.Null);
    }
}
