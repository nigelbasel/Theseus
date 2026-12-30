using Theseus.App.ViewModels;
using Theseus.Model.Board;
using Theseus.Model.Persistence;

namespace Theseus.Tests.ViewModels;

/// <summary>Making a workstream takes as long as the disk does, and says truthfully how it ended.</summary>
[TestFixture]
public class NewWorkstreamCreateTests
{
    private readonly List<string> _refused = [];
    private string _folder = string.Empty;

    [SetUp]
    public void SetUp()
    {
        _refused.Clear();
        _folder = Directory.CreateTempSubdirectory("theseus-create-").FullName;
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [Test]
    public void AComposerReopenedWhileTheLastCardIsMade_StaysOpen()
    {
        TaskCompletionSource written = new();
        NewWorkstreamViewModel composer = Composer(_ => { }, written.Task);
        FillIn(composer, "Contact forms");
        Task making = composer.CreateCommand.ExecuteAsync(null);

        composer.CloseCommand.Execute(null);
        composer.OpenCommand.Execute(null);
        composer.Title = "Another";
        written.SetResult();
        making.GetAwaiter().GetResult();

        Assert.That((composer.IsOpen, composer.Title), Is.EqualTo((true, "Another")));
    }

    [Test]
    public void ACardThatCouldNotBeWritten_IsSaidNotToBeMade_AndTheComposerKeepsWhatWasTyped()
    {
        NewWorkstreamViewModel composer = Composer(_ => { }, Task.FromException(new IOException("the disk is full")));
        FillIn(composer, "Contact forms");

        composer.CreateCommand.Execute(null);

        Assert.That((composer.IsOpen, composer.Title), Is.EqualTo((true, "Contact forms")));
        Assert.That(_refused, Is.EqualTo(new[] { "Contact forms was not made: the disk is full" }));
    }

    [Test]
    public void ACardThatWasWritten_IsNeverSaidNotToBeMade_WhenWhatFollowsFails()
    {
        NewWorkstreamViewModel composer = Composer(_ => throw new IOException("the board is locked"), Task.CompletedTask);
        FillIn(composer, "Contact forms");

        composer.CreateCommand.Execute(null);

        Assert.That(composer.IsOpen, Is.False);
        Assert.That(_refused, Is.EqualTo(new[] { "Contact forms was made, but setting it up failed: the board is locked" }));
    }

    private static void FillIn(NewWorkstreamViewModel composer, string title)
    {
        composer.OpenCommand.Execute(null);
        composer.Title = title;
        composer.WorkingDirectory = Path.GetTempPath();
        composer.Prompt = "Add validation.";
    }

    private NewWorkstreamViewModel Composer(Action<NewWorkstream> created, Task written) =>
        new(new PlanStore(_folder), new TabColourAllocator(), () => ["New"], () => ["Dev"], created)
        {
            OffThread = async (_, work) =>
            {
                Action then = work();
                await written;
                then();
            },
            Refused = (what, _) => _refused.Add(what),
        };
}
