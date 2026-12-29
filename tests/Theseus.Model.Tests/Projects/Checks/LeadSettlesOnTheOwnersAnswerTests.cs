using System.Text.Json.Nodes;
using Theseus.Model.Mcp;
using Theseus.Model.Projects;
using Theseus.Model.Projects.UseCases;
using static Theseus.Tests.Projects.Checks.CheckPasses;

namespace Theseus.Tests.Projects.Checks;

/// <summary>When the lead has asked the owner about a step that did not settle, and the owner answers in the lead's tab, the lead settles the step from that answer.</summary>
[TestFixture]
public class LeadSettlesOnTheOwnersAnswerTests
{
    private const string Why = "Only you can say whether the login may keep its old name.";
    private const string Answer = "Keep the old name.";

    private string _folder = null!;
    private FakeCheckCards _cards = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Directory.CreateTempSubdirectory("theseus-owners-answer-").FullName;
        _cards = new FakeCheckCards();
        _cards.Running.Add("lead");

        for (int pass = 1; pass <= CheckHistory.PassLimit; pass++)
        {
            StepCheckRecords records = Records;
            records.Begin();
            records.Review(Review([Finding($"{pass}.1", text: "Name the class for what it does.")]));
            records.Tests(TestRun());
            new StepCheckEnd(_cards, folder => new StepCheckRecords(folder)).Run(Step);
        }

        Lead.Run(Step, LeadChecksChoice.AskOwner, Why);
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    private CheckStepFacts Step => new("builder", "Build the login", "login", _folder, "nigel/theseus", string.Empty, DateTimeOffset.UnixEpoch);

    private StepCheckRecords Records => new(_folder);

    private LeadSettlesChecks Lead => new(_cards, folder => new StepCheckRecords(folder));

    [TestCase(LeadChecksChoice.RunAgain, "")]
    [TestCase(LeadChecksChoice.SendBack, "Keep LoginName and fix the rest.")]
    public void TheOwnersAnswerInTheLeadsTab_LetsTheLeadSettleTheStep_AndTakesTheQuestionOutOfHisWaits(LeadChecksChoice choice, string note)
    {
        Assert.That(Lead.WhyNot(Step, "lead", choice, note, ownersAnswer: Answer), Is.Null);

        LeadSettlement settled = Lead.Run(Step, choice, note, ownersAnswer: Answer);

        CheckHistory history = Records.Read();
        Assert.Multiple(() =>
        {
            Assert.That(settled.IsRefused, Is.False, settled.Text);
            Assert.That(settled.Text, Does.Contain(Answer));
            Assert.That(history.OwnerAskedBecause, Is.Null, "his question leaves Waits for you");
            Assert.That(history.HasGivenUp, Is.False, "another pass runs");
            Assert.That(_cards.PausesLifted, Is.EqualTo(new[] { "builder" }));
        });
    }

    [Test]
    public void SettleChecks_HandsTheOwnersAnswerOn_WithTheLeadsChoice()
    {
        List<(LeadChecksChoice Choice, string Answer)> settled = [];
        SettleChecksTool tool = new((_, _, choice, _, answer) =>
        {
            settled.Add((choice, answer));
            return Task.FromResult(new ProjectToolOutcome("Done."));
        }, new BoardPatience(BoardPatience.Default), (_, _) => { });

        tool.Call(new McpSession("session", "lead", "Lead"), new JsonObject { ["card"] = "builder", ["choice"] = "run_again", ["owners_answer"] = Answer });

        Assert.That(settled, Is.EqualTo(new[] { (LeadChecksChoice.RunAgain, Answer) }));
    }

    [Test]
    public void WithoutTheOwnersAnswer_TheLeadIsStillToldTheOwnerIsAsked_AndHowToGiveHisAnswer()
    {
        string? why = Lead.WhyNot(Step, "lead", LeadChecksChoice.RunAgain, string.Empty);

        Assert.That(why, Does.Contain("already asked").And.Contain("owners_answer"));
    }

    [Test]
    public void AnAnswerGivenWhenHeWasNotAsked_SettlesTheStep_WithoutSayingHisQuestionLeftHisWaits()
    {
        Records.LetRunOn();
        Records.HandToLead();

        LeadSettlement settled = Lead.Run(Step, LeadChecksChoice.RunAgain, string.Empty, ownersAnswer: Answer);

        Assert.That(settled.Text, Does.Not.Contain(Answer));
    }

    [Test]
    public void TheOwnersAnswer_DoesNotLetTheLeadAskHimAgain()
    {
        Assert.That(Lead.WhyNot(Step, "lead", LeadChecksChoice.AskOwner, "Again?", ownersAnswer: Answer), Does.Contain("already asked"));
    }

    [Test]
    public void ASendBackOnHisAnswer_ThatReachesNoSession_StillTakesHisQuestionOut_AndLeavesTheStepWithTheLead()
    {
        _cards.Unreachable.Add("builder");

        LeadSettlement settled = Lead.Run(Step, LeadChecksChoice.SendBack, "Keep LoginName.", ownersAnswer: Answer);

        CheckHistory history = Records.Read();
        Assert.Multiple(() =>
        {
            Assert.That(settled.IsRefused, Is.True);
            Assert.That(history.OwnerAskedBecause, Is.Null);
            Assert.That(history.IsWithLead, Is.True);
        });
    }
}
