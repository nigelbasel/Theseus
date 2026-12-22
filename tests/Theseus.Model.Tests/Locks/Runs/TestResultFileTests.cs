using Theseus.Model.Locks;

namespace Theseus.Tests.Locks.Runs;

/// <summary>What a runner's result file says ran and failed.</summary>
[TestFixture]
public class TestResultFileTests
{
    [Test]
    public void ATrx_GivesTheTestsThatRan_WithoutThoseSkipped()
    {
        SuiteResult suite = new TestResultFile(new TrxText("app.tests.dll", ("Adds", "Passed"), ("Divides", "Failed"), ("Later", "NotExecuted")).Text).Suites!.Single();

        Assert.Multiple(() =>
        {
            Assert.That((suite.Assembly, suite.Executed, suite.Skipped, suite.Failed), Is.EqualTo(("app.tests.dll", 2, 1, 1)));
            Assert.That(suite.FailedTests, Is.EqualTo(new[] { "Shop.SumTests.Divides" }));
            Assert.That(suite.Tests, Does.Contain(new TestName("Shop.SumTests.Adds").Key));
        });
    }

    [Test]
    public void ATrx_WhoseNamesAreAlreadyFull_DoesNotRepeatTheClass()
    {
        Assert.That(new TestResultFile(new TrxText("a.dll", ("Shop.SumTests.Adds(x: 1)", "Failed")).Text).Suites!.Single().FailedTests,
            Is.EqualTo(new[] { "Shop.SumTests.Adds(x: 1)" }));
    }

    [Test]
    public void ATrxOfAFilterThatMatchedNothing_IsReadAsNoTests_NotAsNoFile()
    {
        Assert.That(new TestResultFile(new TrxText("a.dll").Text).Suites, Is.Empty);
    }

    [Test]
    public void AJUnitFile_CountsFailuresErrorsAndSkips()
    {
        const string text = """
            <testsuites><testsuite name="cart">
              <testcase classname="cart" name="adds" />
              <testcase classname="cart" name="removes"><failure>no</failure></testcase>
              <testcase classname="cart" name="empties"><error>threw</error></testcase>
              <testcase classname="cart" name="later"><skipped /></testcase>
            </testsuite></testsuites>
            """;

        SuiteResult suite = new TestResultFile(text).Suites!.Single();

        Assert.That((suite.Executed, suite.Skipped, suite.Failed), Is.EqualTo((3, 1, 2)));
    }

    [TestCase("not xml")]
    [TestCase("<TestRun><Results>")]
    [TestCase("<html />")]
    [TestCase("<!DOCTYPE x [<!ENTITY a 'b'>]><TestRun>&a;</TestRun>")]
    public void AnyOtherText_GivesNoCounts(string text)
    {
        Assert.That(new TestResultFile(text).Suites, Is.Null);
    }
}
