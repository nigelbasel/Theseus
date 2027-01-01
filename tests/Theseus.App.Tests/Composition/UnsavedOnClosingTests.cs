using System.IO;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using Theseus.App.Composition;
using Theseus.App.ViewModels;
using Theseus.Model.Links;
using Theseus.Model.Persistence;
using Theseus.Model.Proposals;
using Theseus.Model.Settings;
using Theseus.Tests.ViewModels;

namespace Theseus.Tests.Composition;

/// <summary>The app's own stores: what the window changed last is in its file once Theseus has closed.</summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
public sealed class UnsavedOnClosingTests
{
    private string _root = null!;
    private ShellFixture _fixture = null!;
    private StartupState _startup = null!;
    private ServiceProvider _services = null!;

    [SetUp]
    public void SetUp()
    {
        _root = Directory.CreateTempSubdirectory("theseus-closing-").FullName;
        _fixture = new ShellFixture(new DateTimeOffset(2026, 12, 9, 9, 0, 0, TimeSpan.Zero));
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        _startup = TemporaryStartup.Over(_root);
        _services = new TheseusComposition(_startup).Services().AddSingleton(_fixture.Shell).BuildServiceProvider();
    }

    [TearDown]
    public void TearDown()
    {
        _services.Dispose();
        _fixture.Dispose();

        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    [Test]
    public void ALink_IsSaved()
    {
        LinkBook links = _services.GetRequiredService<LinkBook>();
        Unstarted(links.Saves);

        links.Add(LinkKind.HandsOver, "lead", "spike");

        Assert.That(AfterClosing("links.json"), Does.Contain("spike"));
    }

    [Test]
    public void APreference_IsSaved()
    {
        SettingsDocument settings = _services.GetRequiredService<SettingsDocument>();
        Unstarted(settings.Saves);

        settings.Update(now => now with { JiraBaseUrl = "https://changed.test" });

        Assert.That(AfterClosing("settings.json"), Does.Contain("https://changed.test"));
    }

    [Test]
    public void AProposalsDecision_IsSaved()
    {
        ProposalBook proposals = _services.GetRequiredService<ProposalBook>();
        string id = proposals.Propose("lead", "session", new ProposalRequest("Spike", "BRIEF.md", false, null, "Findings.", [], null),
            new ProposalCheckResult(null, [])).Proposal!.Id;
        Unstarted(proposals.Saves);

        proposals.Reject(id, "Not before the release.");

        Assert.That(AfterClosing("proposals.json"), Does.Contain("Not before the release."));
    }

    private static void Unstarted(SavesInTurn saves) => saves.Later = _ => true;

    private string AfterClosing(string file)
    {
        _startup.Files.FlushDeferred();

        return File.ReadAllText(Path.Combine(_root, file));
    }
}
