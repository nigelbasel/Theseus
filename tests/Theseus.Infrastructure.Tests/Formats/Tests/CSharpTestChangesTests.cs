using Theseus.Infrastructure.Formats.Tests;
using Theseus.Model.Projects;

namespace Theseus.Tests.Formats.Tests;

/// <summary>What Theseus says a change did to tests written in C#.</summary>
[TestFixture]
public class CSharpTestChangesTests
{
    private const string Path = "tests/Shop.Tests/BasketTests.cs";

    [TestCase("Assert.That(total, Is.EqualTo(5));", "Assert.That(total, Is.GreaterThan(0));")]
    [TestCase("Assert.That(total, Is.EqualTo(5));", "Assert.That(total, Is.Not.Null);")]
    [TestCase("Assert.That(total, Is.GreaterThan(4));", "Assert.That(total, Is.GreaterThan(0));")]
    [TestCase("Assert.That(total, Is.EqualTo(5));", "Assert.That(total, Is.EqualTo(5).Within(3));")]
    [TestCase("Assert.That(total == 5);", "Assert.That(total > 0);")]
    [TestCase("Assert.Equal(5, total);", "Assert.NotNull(total);")]
    [TestCase("Assert.AreEqual(5, total);", "Assert.IsTrue(total > 0);")]
    [TestCase("total.Should().Be(5);", "total.Should().BeGreaterThan(0);")]
    [TestCase("total.ShouldBe(5);", "total.ShouldNotBeNull();")]
    [TestCase("Assert.That(text, Does.Contain(\"five pounds\"));", "Assert.That(text, Does.Contain(\"five\"));")]
    [TestCase("Assert.That(total, Is.EqualTo(5));", "Assert.That(true);")]
    public void AnAssertionThatDemandsLess_WasLoosened(string before, string after)
    {
        TestComparison compared = Compare(Test(before), Test(after));

        Assert.That(compared.Weakenings.Select(weakening => weakening.What), Has.One.StartsWith("an assertion was loosened"));
        Assert.That(compared.Weakenings[0].Test, Is.EqualTo("BasketTests.TotalIsFive"));
    }

    [TestCase("Assert.That(total, Is.EqualTo(5));", "Assert.That(total, Is.EqualTo(6));")]
    [TestCase("Assert.Equal(5, total);", "Assert.Equal(6, total);")]
    [TestCase("total.Should().Be(5);", "total.Should().Be(6);")]
    [TestCase("Assert.Equal(\"a, (b\", n);", "Assert.Equal(\"c\", n);")]
    [TestCase("Assert.Equal(new[] { 1, 2 }, ns);", "Assert.Equal(new[] { 1, 3 }, ns);")]
    public void AnAssertionThatExpectsSomethingElse_IsListed_AndIsNoWeakening(string before, string after)
    {
        TestComparison compared = Compare(Test(before), Test(after));

        Assert.That(compared.Weakenings, Is.Empty);
        Assert.That(compared.ChangedExpectations, Has.Count.EqualTo(1));
    }

    [Test]
    public void AStricterAssertion_IsNoWeakening()
    {
        Assert.That(Compare(Test("Assert.That(total, Is.Not.Null);"), Test("Assert.That(total, Is.EqualTo(5));")).Weakenings, Is.Empty);
    }

    [TestCase("Assert.That(total, Is.EqualTo(5));", "Assert.That(name, Is.EqualTo(\"x\"));")]
    [TestCase("Assert.Equal(5, total);", "Assert.Equal(5, name);")]
    [TestCase("Assert.Equal(new Dictionary<string, int>(), rows);", "Assert.Equal(new Dictionary<string, int>(), names);")]
    public void AnAssertionReplacedByOneAboutSomethingElse_WasDeleted(string before, string after)
    {
        TestComparison compared = Compare(Test(before), Test(after));

        Assert.That(compared.Weakenings.Single().What, Does.StartWith("an assertion was deleted"));
        Assert.That(compared.ChangedExpectations, Is.Empty);
    }

    [Test]
    public void ATestBelowARecordWithNoBody_IsRead()
    {
        const string Row = "private sealed record Row(string A, int B = (1));\n\n    [Test]";
        string before = Test("Run();", Row);

        Assert.That(Compare(before, Test("Run();", Row.Replace("[Test]", "[Test, Ignore(\"flaky\")]", StringComparison.Ordinal))).Weakenings.Single().What,
            Is.EqualTo("the test is now skipped"));
        Assert.That(Compare(before, "public class BasketTests\n{\n    private sealed record Row(string A, int B = (1));\n}").Weakenings.Single().What,
            Is.EqualTo("the test was deleted"));
        Assert.That(Compare(Test("Run();"), before).Weakenings, Is.Empty);
    }

    [Test]
    public void AnAssertionTakenOut_WasDeleted()
    {
        TestComparison compared = Compare(Test("Assert.That(total, Is.EqualTo(5));\nAssert.That(count, Is.EqualTo(1));"),
            Test("Assert.That(total, Is.EqualTo(5));"));

        Assert.That(compared.Weakenings.Single().What, Is.EqualTo("an assertion was deleted: `Assert.That(count, Is.EqualTo(1))`"));
    }

    [Test]
    public void EveryTestOfAClass_IsRead_ThoughOneFollowsStraightAfterAnother()
    {
        string[] names = ["One", "Two", "Three", "Four"];
        string source = $"public class BasketTests\n{{\n{string.Join("\n\n", names.Select(name => $"    [Test]\n    public void {name}()\n    {{\n        Assert.That({name}, Is.True);\n    }}"))}\n}}";

        WrittenTests read = new CSharpTests().Read(source);

        Assert.That(read.Tests.Select(test => test.Name), Is.EqualTo(names.Select(name => $"BasketTests.{name}")));
        Assert.That(read.Shared, Is.Empty);
    }

    [TestCase("Assert.Collection(items, one => { Assert.Equal(1, one.Id); Assert.Equal(\"a\", one.Name); });", "Assert.Equal(\"a\", one.Name);")]
    [TestCase("Assert.That(() => { Assert.That(one, Is.EqualTo(1)); Assert.That(two, Is.EqualTo(2)); }, Throws.Nothing);", "Assert.That(two, Is.EqualTo(2));")]
    public void AnAssertionTakenOutOfAnother_WasDeleted(string before, string inner)
    {
        TestComparison compared = Compare(Test(before), Test(before.Replace(inner, string.Empty, StringComparison.Ordinal)));

        Assert.That(compared.Weakenings.Select(weakening => weakening.What), Has.One.StartsWith($"an assertion was deleted: `{inner.TrimEnd(';')}`"));
    }

    [TestCase("total.Should().Be(5);", "total\n.Should()\n.NotBeNull();")]
    [TestCase("total.Should().Be(5);", "total.\nShould().\nNotBeNull();")]
    [TestCase("Assert.That(total, Is.EqualTo(5));", "Assert.That(total, Is\n.Not\n.Null);")]
    [TestCase("Assert.That(total, Is.GreaterThan(5).And.LessThan(9));", "Assert.That(total, Is\n.GreaterThan(5)\n.Or\n.LessThan(9));")]
    public void ALooserAssertionOverSeveralLines_WasLoosened(string before, string after)
    {
        Assert.That(Compare(Test(before), Test(after)).Weakenings.Single().What, Does.StartWith("an assertion was loosened"));
    }

    [Test]
    public void AnAssertionCommentedOut_WasDeleted()
    {
        Assert.That(Compare(Test("Assert.That(total, Is.EqualTo(5));"), Test("// Assert.That(total, Is.EqualTo(5));")).Weakenings.Single().What,
            Does.StartWith("an assertion was deleted"));
    }

    [Test]
    public void ATestTakenOut_WasDeleted()
    {
        TestComparison compared = Compare(Test("Assert.That(total, Is.EqualTo(5));"), "public class BasketTests { }");

        Assert.That(compared.Weakenings.Single(), Is.EqualTo(new TestWeakening("BasketTests.TotalIsFive", "the test was deleted", Path)));
    }

    [Test]
    public void ATestWithItsAttributeTakenOff_WasDeleted()
    {
        const string Body = "Assert.That(total, Is.EqualTo(5));";

        Assert.That(Compare(Test(Body), Test(Body, string.Empty)).Weakenings.Select(weakening => weakening.What), Is.EqualTo(new[] { "the test was deleted" }));
    }

    [TestCase("[Test, Ignore(\"slow\")]")]
    [TestCase("[Test]\n[Explicit]")]
    [TestCase("[Fact(Skip = \"slow\")]")]
    [TestCase("[TestMethod, Ignore]")]
    public void ATestMarkedNotToRun_IsNowSkipped(string attributes)
    {
        const string Body = "Assert.That(total, Is.EqualTo(5));";

        Assert.That(Compare(Test(Body), Test(Body, attributes)).Weakenings.Single().What, Is.EqualTo("the test is now skipped"));
    }

    [Test]
    public void AClassMarkedNotToRun_SkipsItsTests()
    {
        string before = Test("Assert.That(total, Is.EqualTo(5));");

        Assert.That(Compare(before, "[Ignore(\"slow\")]\n" + before).Weakenings.Single().What, Is.EqualTo("the test is now skipped"));
    }

    [Test]
    public void ATestThatWasSkippedAlready_IsNoWeakening()
    {
        string skipped = Test("Assert.That(total, Is.EqualTo(5));", "[Test, Ignore(\"slow\")]");

        Assert.That(Compare(skipped, skipped + "\n").Weakenings, Is.Empty);
    }

    [Test]
    public void ARowOfDataTakenOut_WasDeleted()
    {
        const string Body = "Assert.That(total, Is.EqualTo(sum));";

        Assert.That(Compare(Test(Body, "[TestCase(1, 2)]\n[TestCase(3, 4)]"), Test(Body, "[TestCase(1, 2)]")).Weakenings.Single().What,
            Does.Contain("[TestCase(3, 4)]"));
    }

    [Test]
    public void ATestMovedUnchangedToAnotherFile_IsNoWeakening()
    {
        string test = Test("Assert.That(total, Is.EqualTo(5));");

        TestComparison compared = new TestChanges([
            new TestFileChange(Path, test, string.Empty),
            new TestFileChange("tests/Shop.Tests/TotalTests.cs", string.Empty, test.Replace("BasketTests", "TotalTests", StringComparison.Ordinal)),
        ], [new CSharpTests()]).Compare();

        Assert.That(compared.Weakenings, Is.Empty);
    }

    [Test]
    public void ATestMovedToAnotherFileAndSkippedThere_WasDeleted()
    {
        const string Body = "Assert.That(total, Is.EqualTo(5));";

        TestComparison compared = new TestChanges([
            new TestFileChange(Path, Test(Body), string.Empty),
            new TestFileChange("tests/Shop.Tests/TotalTests.cs", string.Empty,
                Test(Body, "[Test, Ignore(\"slow\")]").Replace("BasketTests", "TotalTests", StringComparison.Ordinal)),
        ], [new CSharpTests()]).Compare();

        Assert.That(compared.Weakenings.Single().What, Is.EqualTo("the test was deleted"));
    }

    [TestCase("AssertionsIn(total);")]
    [TestCase("AssertionCount(total);")]
    [TestCase("basket.Assertions(total);")]
    public void ACallWhoseNameOnlyStartsLikeAnAssertionTakenOut_IsNoWeakening(string call)
    {
        Assert.That(Compare(Test(call), Test(string.Empty)).Weakenings, Is.Empty);
    }

    [TestCase("AssertNothingWrong(total);")]
    [TestCase("this.AssertNothingWrong(total);")]
    [TestCase("Baskets.AssertNothingWrong<int>(total);")]
    public void ACallOfTheTestsOwnAssertionTakenOut_WasDeleted(string call)
    {
        Assert.That(Compare(Test(call), Test(string.Empty)).Weakenings.Single().What, Is.EqualTo($"an assertion was deleted: `{call.TrimEnd(';')}`"));
    }

    [Test]
    public void ATestSkippedAlready_MovedToAnotherFile_IsNoWeakening()
    {
        const string Body = "Assert.That(total, Is.EqualTo(5));";
        const string Skipped = "[Test, Ignore(\"slow\")]";

        TestComparison compared = new TestChanges([
            new TestFileChange("tests/A/SlowTests.cs", Test(Body, Skipped), string.Empty),
            new TestFileChange("tests/B/SlowTests.cs", string.Empty, Test(Body, Skipped)),
        ], [new CSharpTests()]).Compare();

        Assert.That(compared.Weakenings, Is.Empty);
    }

    [Test]
    public void ARenamedTestThatAssertsTheSame_IsNoWeakening()
    {
        string before = Test("Assert.That(total, Is.EqualTo(5));");

        Assert.That(Compare(before, before.Replace("TotalIsFive", "ABasketAddsUp", StringComparison.Ordinal)).Weakenings, Is.Empty);
    }

    [Test]
    public void AssertionsOnlyLaidOutDifferently_AreTheSame()
    {
        TestComparison compared = Compare(Test("Assert.That(total, Is.EqualTo(5));"), Test("Assert.That(\n    total,\n    Is.EqualTo(5));"));

        Assert.That(compared.Weakenings, Is.Empty);
        Assert.That(compared.ChangedExpectations, Is.Empty);
    }

    [Test]
    public void AnAssertionInSharedCode_CountsToo()
    {
        const string Shared = "\nprivate static void Check(int total)\n{\n    Assert.That(total, Is.EqualTo(5));\n}\n";
        string before = Test("Check(5);").TrimEnd('}') + Shared + "}";

        Assert.That(Compare(before, before.Replace("Is.EqualTo(5)", "Is.Not.Null", StringComparison.Ordinal)).Weakenings.Single().What,
            Does.StartWith("an assertion was loosened"));
    }

    [Test]
    public void TextThatLooksLikeCode_IsNotReadAsCode()
    {
        const string Body = "string source = \"\"\"\n[Test]\npublic void Fake() { Assert.That(1, Is.EqualTo(1)); }\n\"\"\";\nAssert.That(source, Is.EqualTo($\"{Name(\"}\")}\"));";

        TestComparison compared = Compare(Test(Body), Test("Assert.That(source, Is.EqualTo($\"{Name(\"}\")}\"));"));

        Assert.That(compared.Weakenings, Is.Empty);
    }

    [Test]
    public void ATestInALanguageTheseusDoesNotRead_IsSaidNotToHaveBeenCompared()
    {
        TestComparison compared = new TestChanges([new TestFileChange("tests/test_basket.py", "assert total == 5", "assert total")], [new CSharpTests()]).Compare();

        Assert.That(compared.NotCompared.Single(), Does.Contain("tests/test_basket.py"));
    }

    private static TestComparison Compare(string before, string after) => new TestChanges([new TestFileChange(Path, before, after)], [new CSharpTests()]).Compare();

    private static string Test(string body, string attributes = "[Test]") =>
        $"public class BasketTests\n{{\n    {attributes}\n    public void TotalIsFive()\n    {{\n        {body}\n    }}\n}}";
}
