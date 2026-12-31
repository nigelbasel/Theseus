using Theseus.Model.Questions;

namespace Theseus.Tests.Questions;

/// <summary>Which words name a part of the plan by its number.</summary>
[TestFixture]
public class PlanNumbersTests
{
    [TestCase("Start objective 4.7 now?", "objective 4.7")]
    [TestCase("Move it to Phase 2?", "Phase 2")]
    [TestCase("Is criterion 3 met?", "criterion 3")]
    [TestCase("Drop objectives 1.2 and 1.3?", "objectives 1.2")]
    [TestCase("Is objective number 5 done?", "objective number 5")]
    public void APartOfThePlanNamedByNumber_IsRefused_NamingIt(string words, string found)
    {
        Assert.That(new PlanNumbers().WhyRefused(words), Does.Contain($"\"{found}\"").And.Contain("title"));
    }

    [TestCase("Use version 2.4 on port 4700?")]
    [TestCase("Should both objectives run at once?")]
    [TestCase("Are 3 criteria enough?")]
    [TestCase("Start \"Phase 2 of the clinic\" now?")]
    [TestCase("")]
    [TestCase(null)]
    public void OtherWords_AreNot(string? words)
    {
        Assert.That(new PlanNumbers().WhyRefused(words), Is.Null);
    }

    [Test]
    public void EveryTextGiven_IsRead()
    {
        Assert.That(new PlanNumbers().WhyRefused("Which first?", "The login", "Leave it to phase 3"), Does.Contain("phase 3"));
    }
}
