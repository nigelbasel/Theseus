using System.Diagnostics;
using System.Text.Json;
using Theseus.Tests.Architecture;

namespace Theseus.Tests.Locks;

/// <summary>
/// The PreToolUse guard under Node, fed the hook input a session's Bash call produces.
/// </summary>
[TestFixture]
public class LockGuardTests
{
    [TestCase("dotnet build Theseus.slnx -c Debug")]
    [TestCase("dotnet build C:/dev/git/Theseus/Theseus.slnx")]
    [TestCase("dotnet build tests/Theseus.App.Tests")]
    public void ATheseusBuild_IsAllowedWithoutTheScript(string command)
    {
        Assert.That(Guard(command), Does.Not.Contain("\"deny\""));
    }

    [TestCase("cd /c/dev/git/Theseus && dotnet test Theseus.slnx --no-build --logger \"console;verbosity=detailed\"")]
    [TestCase("dotnet test tests/Theseus.App.Tests --no-build --filter FullyQualifiedName~Locks")]
    [TestCase("dotnet vstest bin/Theseus.Model.Tests.dll")]
    public void ATheseusSuite_IsRefused_SayingItWaitsForMemoryAndTakesNoLock(string command)
    {
        Assert.That(Guard(command), Does.Contain("\"deny\"").And.Contain("free memory").And.Contain("takes no lock"));
    }

    [TestCase("bash ~/.claude/bin/ndc-test-lock.sh run \"me\" \"App\" -- dotnet test tests/Theseus.App.Tests --no-build")]
    [TestCase("bash ~/.claude/bin/ndc-test-lock.sh queue \"me\" \"App\" -- dotnet test Theseus.slnx --no-build")]
    public void ATheseusSuite_ThroughTheScript_IsAllowed(string command)
    {
        Assert.That(Guard(command), Does.Not.Contain("\"deny\""));
    }

    [TestCase("dotnet test --no-build")]
    [TestCase("for p in tests/*; do dotnet test $p --no-build; done")]
    [TestCase("for p in Theseus.App Theseus.Model; do dotnet test tests/$p.Tests; done")]
    [TestCase("dotnet test --no-build --filter FullyQualifiedName~LockGuardTests")]
    [TestCase("dotnet test -c Debug --logger \"trx;LogFileName=Tests.dll\" > Tests.log 2>&1")]
    [TestCase("dotnet test .")]
    [TestCase("out=$(dotnet test --no-build 2>&1)")]
    [TestCase("echo \"$(cd tests; dotnet test --no-build)\"")]
    [TestCase("(cd tests && dotnet test)")]
    [TestCase("bash -c \"cd tests && dotnet test\"")]
    [TestCase("MSBUILDDISABLENODEREUSE=1 timeout 600 dotnet test")]
    public void AnUnnamedTestRun_InATheseusTree_IsRefused(string command)
    {
        Assert.That(Guard(command, folder: new SourceTree().Root), Does.Contain("\"deny\"").And.Contain("free memory"));
    }

    [TestCase("grep -rn \"dotnet test\" docs")]
    [TestCase("git commit -m \"Say dotnet test once\"")]
    [TestCase("git commit -m \"$(cat <<'EOF'\nSay dotnet test once\nEOF\n)\"")]
    [TestCase("cd ~ && dotnet test")]
    [TestCase("dotnet test ../../Fabrikam/Fabrikam.Specs")]
    public void ACommandInATheseusTree_ThatRunsNoneOfItsTests_IsAllowed(string command)
    {
        Assert.That(Guard(command, folder: new SourceTree().Root), Does.Not.Contain("\"deny\""));
    }

    [TestCase("dotnet test \"{0}/\"")]
    [TestCase("Push-Location {0}; dotnet test")]
    public void AnUnnamedTestRun_OfATheseusTree_FromOutsideIt_IsRefused(string command)
    {
        string root = new SourceTree().Root.Replace('\\', '/');

        Assert.That(Guard(string.Format(command, root), folder: Path.GetTempPath()), Does.Contain("\"deny\""));
    }

    [Test]
    public void AnUnnamedTestRun_AfterChangingToATheseusTree_IsRefused()
    {
        string tests = Path.Combine(new SourceTree().Root, "tests", "Theseus.Model.Tests").Replace('\\', '/');

        Assert.That(Guard($"cd \"{tests}\" && dotnet test --no-build"), Does.Contain("\"deny\""));
    }

    [TestCase("dotnet test --no-build")]
    [TestCase("dotnet test Fabrikam.Contacts.UnitTests")]
    public void ATestRunElsewhere_IsStillAllowed(string command)
    {
        Assert.That(Guard(command, folder: Path.GetTempPath()), Does.Not.Contain("\"deny\""));
    }

    [TestCase("dotnet build Fabrikam.Messaging.sln")]
    [TestCase("dotnet test CORP.slnf --no-build")]
    [TestCase("dotnet test Fabrikam.Config.Persistence.Tests --no-build")]
    [TestCase("dotnet build Theseus.slnx && dotnet test Other.sln")]
    public void OtherSolutionsAndContainerSuites_AreStillRefused(string command)
    {
        Assert.That(Guard(command), Does.Contain("\"deny\""));
    }

    [TestCase("git commit -m \"Mention ndc-test-lock.sh in a message\"")]
    [TestCase("Select-String -Path tools\\locks\\ndc-test-lock.sh -Pattern 'run'")]
    [TestCase("git log --oneline -- tools/locks/ndc-test-lock.sh")]
    public void APowerShellCommandThatOnlyMentionsTheLockScript_IsAllowed(string command)
    {
        Assert.That(Guard(command, "PowerShell"), Does.Not.Contain("\"deny\""));
    }

    [TestCase("bash ~/.claude/bin/ndc-test-lock.sh run \"me\" \"suite\" -- dotnet test Other.sln")]
    [TestCase("bash \"$HOME/.claude/bin/ndc-test-lock.sh\" wait \"me\" \"suite\"")]
    public void RunningTheLockScriptThroughWslBashFromPowerShell_IsStillRefused(string command)
    {
        Assert.That(Guard(command, "PowerShell"), Does.Contain("\"deny\""));
    }

    [TestCase("& \"C:\\Program Files\\Git\\bin\\bash.exe\" \"$HOME/.claude/bin/ndc-test-lock.sh\" run \"me\" \"suite\" -- dotnet test Other.sln")]
    public void RunningTheLockScriptThroughGitBashFromPowerShell_IsAllowed(string command)
    {
        Assert.That(Guard(command, "PowerShell"), Does.Not.Contain("\"deny\""));
    }

    [TestCase("echo ndc-test-lock.sh && dotnet test Other.sln")]
    [TestCase("grep -n run tools/locks/ndc-test-lock.sh; dotnet build Fabrikam.Messaging.sln")]
    public void MentioningTheLockScript_DoesNotExemptAnUnlockedRunInTheSameCommand(string command)
    {
        Assert.That(Guard(command), Does.Contain("\"deny\""));
    }

    private static string Guard(string command, string tool = "Bash", string? folder = null)
    {
        string? node = FindNode();
        if (node is null)
        {
            Assert.Ignore("Node is not installed here.");
        }

        string script = Path.Combine(new SourceTree().Root, "tools", "locks", "ndc-test-lock-guard.js");
        ProcessStartInfo start = new ProcessStartInfo(node!, $"\"{script}\"")
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };
        start.Environment["THESEUS_LOCKS_URL"] = "http://localhost:1/locks";

        using Process process = Process.Start(start)!;
        process.StandardInput.Write(JsonSerializer.Serialize(new { tool_name = tool, tool_input = new { command }, cwd = folder }));
        process.StandardInput.Close();
        string output = process.StandardOutput.ReadToEnd();
        process.WaitForExit(30_000);

        return output;
    }

    private static string? FindNode() =>
        (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator)
            .Select(directory => Path.Combine(directory, "node.exe"))
            .FirstOrDefault(File.Exists);
}
