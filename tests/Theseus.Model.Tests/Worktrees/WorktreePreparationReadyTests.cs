using Theseus.Model.Domain;
using Theseus.Model.Worktrees;

namespace Theseus.Tests.Worktrees;

[TestFixture]
public class WorktreePreparationReadyTests
{
    private static readonly DateTimeOffset Nine = new(2026, 12, 9, 9, 0, 0, TimeSpan.Zero);

    [Test]
    public void ACardWhoseRowNamesNoRepos_IsReadyAsItWas_WithNothingAdded()
    {
        Workstream card = Card([], null);

        (Workstream ready, IReadOnlyList<string> added) = WorktreePreparation.Nothing.Ready(card, SameFolder);

        Assert.Multiple(() =>
        {
            Assert.That(ready, Is.SameAs(card));
            Assert.That(added, Is.Empty);
        });
    }

    [Test]
    public void ACardWithRepos_GainsTheFoldersItLacked_AndOpensWithThemAfterItsOwnInstruction()
    {
        WorktreePreparation prepared = new(
            [new PreparedRepo("alpha", @"C:\src\alpha", @"C:\work\x\alpha", "nigel/x", WorktreeKind.Made),
             new PreparedRepo("beta", @"C:\src\beta", @"C:\work\x\beta", "nigel/x", WorktreeKind.Adopted)],
            "nigel/x", null);

        (Workstream ready, IReadOnlyList<string> added) = prepared.Ready(Card([@"c:\work\x\beta"], "Carry on."), SameFolder);

        Assert.Multiple(() =>
        {
            Assert.That(added, Is.EqualTo(new[] { @"C:\work\x\alpha" }));
            Assert.That(ready.AddDirectories, Is.EqualTo(new[] { @"c:\work\x\beta", @"C:\work\x\alpha" }));
            Assert.That(ready.StartInstruction, Is.EqualTo($"Carry on.{Environment.NewLine}{Environment.NewLine}{prepared.Opening}"));
        });
    }

    [Test]
    public void ACardWithNoInstruction_OpensWithItsReposAlone()
    {
        WorktreePreparation prepared = new([new PreparedRepo("alpha", @"C:\src\alpha", @"C:\work\x\alpha", "nigel/x", WorktreeKind.Made)], "nigel/x", null);

        Assert.That(prepared.Ready(Card([], null), SameFolder).Ready.StartInstruction, Is.EqualTo(prepared.Opening));
    }

    private static bool SameFolder(string? one, string other) => string.Equals(one, other, StringComparison.OrdinalIgnoreCase);

    private static Workstream Card(IReadOnlyList<string> folders, string? instruction) =>
        new Workstream("card", "Card", "#208DD7", false, @"C:\work", folders, "Carry on.", 0, "New", false, false, false, null, [], null, Nine)
        {
            StartInstruction = instruction,
        };
}
