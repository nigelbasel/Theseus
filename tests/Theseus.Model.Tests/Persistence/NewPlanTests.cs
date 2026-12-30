using Theseus.Model.Abstractions;
using Theseus.Model.Domain;
using Theseus.Model.Persistence;

namespace Theseus.Tests.Persistence;

/// <summary>A new plan never replaces another card's, even when both are made at the same moment.</summary>
[TestFixture]
public class NewPlanTests
{
    private string _folder = string.Empty;

    [SetUp]
    public void SetUp() => _folder = Directory.CreateTempSubdirectory("theseus-new-plan-").FullName;

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [Test]
    public void CardsOfOneTitle_MadeAtOnce_EachKeepTheirOwnPlan()
    {
        ISessionPlanFiles plans = new PlanStore(_folder);
        string[] prompts = [.. Enumerable.Range(0, 16).Select(card => $"Prompt {card}")];

        Parallel.ForEach(prompts, prompt => plans.AddNew(Plan(prompt), []));

        Assert.That(plans.Keys().Select(key => plans.TryRead(key)!.Prompt), Is.EquivalentTo(prompts));
    }

    [Test]
    public void AKeyThatIsTaken_IsNotWrittenOver()
    {
        ISessionPlanFiles plans = new PlanStore(_folder);
        plans.Write("fix-login", Plan("The first."));

        bool added = plans.TryAdd("fix-login", Plan("The second."));

        Assert.That((added, plans.TryRead("fix-login")!.Prompt), Is.EqualTo((false, "The first.")));
    }

    private static SessionPlan Plan(string prompt) => new(1, "Fix login", "#208DD7", @"C:\work", [], null, "2026-12-30T09:00:00", prompt);
}
