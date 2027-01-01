using System.IO;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using Theseus.App.Composition;
using Theseus.App.ViewModels;
using Theseus.Model.Domain;
using Theseus.Model.Duties;
using Theseus.Model.Persistence;
using Theseus.Model.Projects;
using Theseus.Tests.ViewModels;

namespace Theseus.Tests.Composition;

/// <summary>What a press changed in the smaller stores is in its file once Theseus has closed, though its save had not begun.</summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
public sealed class UnsavedStoresOnClosingTests
{
    private static readonly DateTimeOffset Nine = new(2026, 12, 9, 9, 0, 0, TimeSpan.Zero);

    private string _root = null!;
    private ShellFixture _fixture = null!;
    private StartupState _startup = null!;
    private ServiceProvider _services = null!;

    [SetUp]
    public void SetUp()
    {
        _root = Directory.CreateTempSubdirectory("theseus-closing-").FullName;
        _fixture = new ShellFixture(Nine);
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
    public void TheShellsStores_AreSaved()
    {
        ShellStores stores = _services.GetRequiredService<ShellStores>();
        SpecAcceptanceStore acceptances = stores.Acceptances;
        SpecAtGate spec = new("alpha", "parser", SpecIdentity.Hash("# Spec of the parser"), "# Spec of the parser", WorkstreamSource.None);
        Unstarted(stores.CardEvents.Saves, stores.OwnerEvents.Saves, stores.ReportsOpened.Saves, acceptances.Saves, acceptances.Texts!.Saves, stores.Reported.Saves,
            stores.LeftPaused.Saves, stores.CarriedAnswers.Saves);

        stores.CardEvents.Append(new CardEvent(Nine, "card", "A duty was paused") { Kind = CardEventKind.Duty });
        stores.OwnerEvents.Add(new OwnerEvent("card", "The owner confirmed it.", Nine));
        stores.ReportsOpened.Open("lk-1", Nine);
        acceptances.AcceptIfConfirmed(spec, _ => true, Nine);
        stores.Reported.Report(new ReportedAcceptance("alpha", "parser", spec.ContentHash, "card", "Card one", "accept it", Nine));
        stores.LeftPaused.Leave("paused-card", Nine);
        stores.CarriedAnswers.Keep("asked-card", new CarriedAnswer("Card", "Use the second one.", "session", Nine));
        string[] before = [.. Directory.GetFiles(_root, "*.json").Select(file => Path.GetFileName(file)).Intersect(["left-paused.json", "carried-answers.json"])];
        _startup.Files.FlushDeferred();

        Assert.Multiple(() =>
        {
            Assert.That(before, Is.Empty, "neither was saved before closing");
            Assert.That(InTheFile("left-paused.json"), Does.Contain("paused-card"));
            Assert.That(InTheFile("carried-answers.json"), Does.Contain("Use the second one."));
            Assert.That(InTheFile("card-events.jsonl"), Does.Contain("A duty was paused"));
            Assert.That(InTheFile("owner-events.jsonl"), Does.Contain("The owner confirmed it."));
            Assert.That(InTheFile("reports-opened.json"), Does.Contain("lk-1"));
            Assert.That(InTheFile("spec-acceptances.json"), Does.Contain("parser"));
            Assert.That(InTheFile("accepted-spec-texts.json"), Does.Contain("Spec of the parser"));
            Assert.That(InTheFile("reported-acceptances.json"), Does.Contain("Card one"));
        });
    }

    [Test]
    public void ADuty_IsSaved()
    {
        DutyBook duties = _services.GetRequiredService<DutyBook>();
        Unstarted(duties.Saves);

        duties.Set("card", "Check in", "Say how it went.", DutyCadence.Every(TimeSpan.FromHours(1)), DutyEnd.Never, null);
        _startup.Files.FlushDeferred();

        Assert.That(InTheFile("duties.json"), Does.Contain("Check in"));
    }

    [Test]
    public void WhatWasSentBack_AndTheNotesOnIt_AreSaved()
    {
        SentBackBook sentBack = _services.GetRequiredService<SentBackBook>();
        PassageNoteBook notes = _services.GetRequiredService<PassageNoteBook>();
        Unstarted(sentBack.Saves, sentBack.HistorySaves, notes.Saves);

        sentBack.Add(new SentBack("card", "report", "It names no test.", Nine));
        notes.Keep("lk-1", "v1", [new PassageNote("Twelve tests run.", "Tests", "Which twelve?")]);
        _startup.Files.FlushDeferred();

        Assert.Multiple(() =>
        {
            Assert.That(InTheFile("sent-back.json"), Does.Contain("It names no test."));
            Assert.That(InTheFile("sent-back.history.jsonl"), Does.Contain("It names no test."));
            Assert.That(InTheFile("passage-notes.json"), Does.Contain("Which twelve?"));
        });
    }

    private static void Unstarted(params SavesInTurn[] saves)
    {
        foreach (SavesInTurn each in saves)
        {
            each.Later = _ => true;
        }
    }

    private string InTheFile(string name) => File.ReadAllText(Path.Combine(_root, name));
}
