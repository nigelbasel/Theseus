using System.Xml;
using System.Xml.Linq;

namespace Theseus.Model.Locks;

/// <summary>A test runner's result file, a trx or a JUnit XML one, read for what ran and what failed.</summary>
public sealed class TestResultFile
{
    /// <summary>Reads a result file's text.</summary>
    public TestResultFile(string text)
    {
        Suites = Parsed(text)?.Root is { } root ? Read(root) : null;
    }

    /// <summary>What each assembly did, none when nothing ran; null when the text is neither format.</summary>
    public IReadOnlyList<SuiteResult>? Suites { get; }

    private static XDocument? Parsed(string text)
    {
        try
        {
            using StringReader source = new(text);
            using XmlReader reader = XmlReader.Create(source, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });

            return XDocument.Load(reader);
        }
        catch (XmlException)
        {
            return null;
        }
    }

    private static List<SuiteResult>? Read(XElement root) => root.Name.LocalName switch
    {
        "TestRun" => Suited(TrxResults(root)),
        "testsuites" or "testsuite" => Suited(root.Descendants().Where(element => element.Name.LocalName == "testcase").Select(JUnitResult)),
        _ => null,
    };

    private static List<SuiteResult> Suited(IEnumerable<(string Assembly, string Test, TestOutcome Outcome)> results) =>
    [
        .. results.GroupBy(result => result.Assembly, StringComparer.OrdinalIgnoreCase).Select(suite =>
        {
            List<(string Assembly, string Test, TestOutcome Outcome)> ran = [.. suite.Where(result => result.Outcome != TestOutcome.Skipped)];
            List<string> failed = [.. ran.Where(result => result.Outcome == TestOutcome.Failed).Select(result => result.Test)];

            return new SuiteResult(suite.Key, ran.Count, suite.Count() - ran.Count, failed.Count, failed, [.. ran.Select(result => new TestName(result.Test).Key)]);
        }),
    ];

    private static IEnumerable<(string Assembly, string Test, TestOutcome Outcome)> TrxResults(XElement root)
    {
        XNamespace trx = root.Name.Namespace;
        Dictionary<string, XElement> definitions = root.Elements(trx + "TestDefinitions").Elements(trx + "UnitTest")
            .GroupBy(test => Attribute(test, "id")).ToDictionary(same => same.Key, same => same.First());

        foreach (XElement result in root.Elements(trx + "Results").Elements(trx + "UnitTestResult"))
        {
            XElement? definition = definitions.GetValueOrDefault(Attribute(result, "testId"));
            string className = Attribute(definition?.Element(trx + "TestMethod"), "className").Split(',')[0].Trim();
            string name = Attribute(result, "testName");
            string full = className.Length == 0 || name.StartsWith(className + ".", StringComparison.Ordinal) ? name : $"{className}.{name}";

            yield return (Path.GetFileName(Attribute(definition, "storage")), full, Attribute(result, "outcome") switch
            {
                "Failed" or "Error" or "Timeout" or "Aborted" => TestOutcome.Failed,
                "NotExecuted" or "NotRunnable" or "Inconclusive" or "Pending" or "Disconnected" => TestOutcome.Skipped,
                _ => TestOutcome.Passed,
            });
        }
    }

    private static (string Assembly, string Test, TestOutcome Outcome) JUnitResult(XElement test)
    {
        HashSet<string> marks = [.. test.Elements().Select(element => element.Name.LocalName)];
        string className = Attribute(test, "classname");
        string name = Attribute(test, "name");
        TestOutcome outcome = marks.Contains("failure") || marks.Contains("error") ? TestOutcome.Failed
            : marks.Contains("skipped") ? TestOutcome.Skipped
            : TestOutcome.Passed;

        return (string.Empty, className.Length == 0 ? name : $"{className}.{name}", outcome);
    }

    private static string Attribute(XElement? element, string name) => element?.Attribute(name)?.Value ?? string.Empty;
}
