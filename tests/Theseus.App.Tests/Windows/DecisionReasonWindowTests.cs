using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Theseus.App;
using Theseus.App.ViewModels;
using Theseus.App.Views;
using Theseus.Model.Links;
using Theseus.Model.Projects;
using static Theseus.Tests.Windows.DialogHost;

namespace Theseus.Tests.Windows;

/// <summary>
/// Every window that accepts has a way to send back beside it, and every reason is typed in a box with room for several
/// paragraphs and given on word for word.
/// </summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
public class DecisionReasonWindowTests
{
    private const string Words = "  First, the scenarios.\r\n\r\nSecond:\r\n  - keep the names ";

    [Test]
    public void TheReportWindow_HasSendBackBesideAccept_AndALargeBox_SentWordForWord()
    {
        List<string> sent = [];
        ReportWindowViewModel model = new(new ReportToRead("lk-1", "Build", @"C:\work\REPORT.md", null, []) { Summary = text => new ReportSummary(text, [], []) },
            _ => null, (_, reason) =>
            {
                sent.Add(reason);

                return new SendBackOutcome(null, string.Empty);
            }, _ => { });
        Finish(model.LoadAsync(_ => "# Report\n"));
        ReportWindow window = (ReportWindow)Open(new ReportWindow(model));

        try
        {
            BesideEachOther(window.AcceptButton, window.SendBackButton);
            Press(window.SendBackButton);
            Large(window.ReasonBox);
            window.ReasonBox.Text = Words;
            Press(window.ConfirmSendBackButton);

            Assert.That(sent, Is.EqualTo(new[] { Words }));
        }
        finally
        {
            window.Close();
        }
    }

    [Test]
    public void TheSpecWindow_HasSendBackBesideAccept_AndALargeBox_SentWordForWord()
    {
        List<string> sent = [];
        SpecAtGate spec = new("p", "step", SpecIdentity.Hash("# Spec\n"), "# Spec\n", new WorkstreamSource(null));
        SpecWindow window = (SpecWindow)Open(new SpecWindow(new SpecWindowViewModel(spec, shown => shown, _ => null, _ => true, _ => { }, (_, reason) =>
        {
            sent.Add(reason);

            return string.Empty;
        })));

        try
        {
            BesideEachOther(window.AcceptButton, window.RejectButton);
            Press(window.RejectButton);
            Large(window.NoteBox);
            window.NoteBox.Text = Words;
            Press(window.ConfirmRejectButton);

            Assert.That(sent, Is.EqualTo(new[] { Words }));
        }
        finally
        {
            window.Close();
        }
    }

    [Test]
    public void TheReasonWindow_OfALostReportAndOfTheBoardsRows_HasALargeBoxThatGrows_AndGivesTheWordsAsTyped()
    {
        ReasonWindow window = (ReasonWindow)Open(new ReasonWindow(ReasonAsked.ToAcceptWithoutAReport));

        try
        {
            Assert.That(window.ActionButton.IsEnabled, Is.False, "no reason, no decision");
            Large(window.ReasonBox);
            double before = window.ReasonBox.ActualHeight;
            window.Height += 200;
            Pump();
            Assert.That(window.ReasonBox.ActualHeight, Is.GreaterThan(before + 150));
        }
        finally
        {
            window.Close();
        }

        ReasonWindow given = new(ReasonAsked.ToCloseAsNotNeeded);
        given.ReasonBox.Text = Words;
        Press(given.ActionButton);

        Assert.That(given.Reason, Is.EqualTo(Words));
    }

    [Test]
    public void TheLostReportsRow_HasTheThreeWaysOnBesideEachOther_AndTheHandoffOnlyUnderMore()
    {
        LinkDecisions decisions = new(_ => null, _ => null, (_, _) => null, (_, _) => null, (_, _) => null, (_, _) => { });
        Link link = new("lk-1", LinkKind.ReportsBack, "spike", "lead", DateTimeOffset.UnixEpoch, "board");
        Window window = Open(new Window { Content = new LostReportActions { DataContext = new LostReportViewModel(link, "Spike", null, decisions, _ => { }) }, Width = 700, Height = 300 });

        try
        {
            Assert.That(Descendants(window).OfType<Button>().Select(button => button.Content),
                Is.EqualTo(new[] { "Ask for the report", "Accept without a report…", "Not needed…" }));
            MenuItem more = Descendants(window).OfType<MenuItem>().Single();
            Assert.That((more.Header, more.Items.OfType<MenuItem>().Single().Header), Is.EqualTo(((object)"More", (object)"Open handoff")));
        }
        finally
        {
            window.Close();
        }
    }

    [Test]
    public void TheAcceptSpecQuestion_HasSendBackBesideAccept()
    {
        QuestionWindow window = (QuestionWindow)Open(new QuestionWindow("Accept spec?", "Accept it?", "_Accept spec", "Send _back…"));

        try
        {
            BesideEachOther(window.ActionButton, window.SecondActionButton);
        }
        finally
        {
            window.Close();
        }
    }

    private static void BesideEachOther(Button accept, Button reject)
    {
        Assert.That((accept.IsVisible, reject.IsVisible), Is.EqualTo((true, true)));
        Assert.That(accept.Parent, Is.SameAs(reject.Parent));
    }

    private static void Large(TextBox box)
    {
        Pump();
        Assert.That((box.IsVisible, box.AcceptsReturn, box.TextWrapping), Is.EqualTo((true, true, TextWrapping.Wrap)));
        Assert.That(box.ActualHeight, Is.GreaterThanOrEqualTo(150));
    }

    private static void Press(Button button)
    {
        Assert.That(button.IsEnabled, Is.True);
        button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        button.Command?.Execute(null);
        Pump();
    }

    private static void Finish(Task loading)
    {
        while (!loading.IsCompleted)
        {
            Pump();
        }
    }
}
