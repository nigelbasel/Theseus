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
    public void Create_ClosesAtOnce_AndNoOtherOpens_UntilTheCardIsMade()
    {
        TaskCompletionSource written = new();
        List<NewWorkstream> made = [];
        NewWorkstreamViewModel composer = Composer(made.Add, written.Task);
        FillIn(composer, "Contact forms");

        Task making = composer.CreateCommand.ExecuteAsync(null);
        (bool, bool) meanwhile = (composer.IsOpen, composer.OpenCommand.CanExecute(null));
        written.SetResult();
        making.GetAwaiter().GetResult();

        Assert.That((meanwhile, composer.OpenCommand.CanExecute(null)), Is.EqualTo(((false, false), true)));
        Assert.That(made, Has.Count.EqualTo(1));
    }

    [Test]
    public void CreatePressedTwice_MakesOneCard()
    {
        TaskCompletionSource written = new();
        List<NewWorkstream> made = [];
        NewWorkstreamViewModel composer = Composer(made.Add, written.Task);
        FillIn(composer, "Contact forms");

        Task first = composer.CreateCommand.ExecuteAsync(null);
        Task second = composer.CreateCommand.ExecuteAsync(null);
        written.SetResult();
        Task.WhenAll(first, second).GetAwaiter().GetResult();

        Assert.That((made.Count, new PlanStore(_folder).Keys().Count), Is.EqualTo((1, 1)));
    }

    [Test]
    public void ACard_JoinsTheProjectItsComposerWasOpenedFrom()
    {
        string? shown = "first";
        List<NewWorkstream> made = [];
        NewWorkstreamViewModel composer = Composer(made.Add, Task.CompletedTask, () => shown);
        FillIn(composer, "Contact forms");
        shown = "second";

        composer.CreateCommand.Execute(null);

        Assert.That(made.Single().IntoProject, Is.EqualTo("first"));
    }

    [Test]
    public void ACardThatCouldNotBeWritten_IsSaidNotToBeMade_AndTheComposerKeepsWhatWasTyped()
    {
        NewWorkstreamViewModel composer = Composer(_ => { }, Task.FromException(new IOException("the disk is full")));
        FillIn(composer, "Contact forms");

        composer.CreateCommand.Execute(null);

        Assert.That((composer.IsOpen, composer.Title, composer.WhyNotMade),
            Is.EqualTo((true, "Contact forms", "Contact forms was not made: the disk is full")));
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

    private NewWorkstreamViewModel Composer(Action<NewWorkstream> created, Task written, Func<string?>? opensInto = null) =>
        new(new PlanStore(_folder), new TabColourAllocator(), () => ["New"], () => ["Dev"], created)
        {
            OffThread = async (_, work) =>
            {
                Action then = work();
                await written;
                then();
            },
            OpensInto = opensInto,
            Refused = (what, _) => _refused.Add(what),
        };
}
