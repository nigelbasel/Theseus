namespace Theseus.Tests;

/// <summary>A trx result file as VSTest writes it: the class is in the definition, the method alone in the result.</summary>
public sealed class TrxText(string assembly, params (string Name, string Outcome)[] tests)
{
    /// <summary>The file's text.</summary>
    public string Text => $"""
        <?xml version="1.0" encoding="utf-8"?>
        <TestRun id="1" xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
          <Results>{string.Concat(tests.Select((test, index) => $"<UnitTestResult testId=\"{index}\" testName=\"{test.Name}\" outcome=\"{test.Outcome}\" />"))}</Results>
          <TestDefinitions>{string.Concat(tests.Select((test, index) => $"<UnitTest id=\"{index}\" name=\"{test.Name}\" storage=\"c:\\x\\{assembly}\"><TestMethod className=\"Shop.SumTests\" name=\"{test.Name}\" /></UnitTest>"))}</TestDefinitions>
        </TestRun>
        """;
}
