namespace Theseus.Tests.Guards;

/// <summary>
/// The no-nul guard: in Git Bash a redirect to <c>nul</c> makes a real file Windows cannot delete, so the Bash tool's
/// command is refused, while cmd's own redirects, heredoc bodies and other tools pass.
/// </summary>
[TestFixture]
public class NoNulRedirectGuardTests
{
    private readonly GuardRun _guard = new("tools/guards/no-nul-redirect-guard.js");

    [TestCase("ls 2>nul")]
    [TestCase("ls > nul")]
    [TestCase("ls &>NUL")]
    [TestCase("ls >>nul; echo done")]
    [TestCase("echo hi>nul")]
    [TestCase("ls missing 2>nul")]
    [TestCase("cat <<< \"x\"\necho hi > nul")]
    [TestCase("cmd /c dir | sort > nul")]
    [TestCase("cmd /c dir >nul")]
    [TestCase("ls & echo hi >nul")]
    public void ARedirectToNulInGitBash_IsRefused(string command)
    {
        Assert.That(_guard.Decision("Bash", command), Is.EqualTo("deny"));
    }

    [TestCase("ls 2>/dev/null")]
    [TestCase("cmd /c \"dir >nul\"")]
    [TestCase("cat > run.cmd <<'EOF'\ndir >nul\nEOF")]
    [TestCase("ls nul.txt")]
    [TestCase("cmd /c \"echo a && echo b >nul\"")]
    [TestCase("git commit -m \"no 2>nul here\"")]
    [TestCase("echo 'a >nul' && ls")]
    public void EverythingElse_Passes(string command)
    {
        Assert.That(_guard.Decision("Bash", command), Is.Null);
    }

    [Test]
    public void APowerShellCommand_Passes_BecauseNulIsItsNullDevice()
    {
        Assert.That(_guard.Decision("PowerShell", "Get-ChildItem 2>nul"), Is.Null);
    }
}
