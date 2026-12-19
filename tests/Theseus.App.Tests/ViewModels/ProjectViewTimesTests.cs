using Theseus.App.ViewModels;
using Theseus.Model.Projects;
using Theseus.Model.Reporting.Time;
using Theseus.Tests.Projects;
using static Theseus.Tests.Projects.ProjectViewFixtures;
using static Theseus.Tests.Reporting.Time.TimeFixtures;

namespace Theseus.Tests.ViewModels;

[TestFixture]
public sealed class ProjectViewTimesTests
{
    private TestProjectsFolder _folder = null!;
    private ProjectViews _views = null!;
    private TimeTotals _totals = TimeTotals.None;

    [SetUp]
    public void SetUp()
    {
        _folder = TestProjectsFolder.Create();
        _views = new ProjectViews(_folder);
        _totals = new TimeTotals(Data(Facts(
            [
                Machine("one", At(9), At(11), project: BuildYourMarket) with { PieceId = "p1" },
                Attended("one", At(9), At(9, 30), project: BuildYourMarket) with { PieceId = "p1" },
                Machine("two", At(12), At(13), project: BuildYourMarket) with { PieceId = "p2" },
                Machine("host", At(13), At(14), project: BuildYourMarket) with { PieceId = "p3" },
                Attended("project: " + BuildYourMarket, At(15), At(15, 6), project: BuildYourMarket),
            ])),
            [
                new PieceIdEntry("p1", BuildYourMarket, "bym-mcp-identity", ["one"]),
                new PieceIdEntry("p2", BuildYourMarket, "bym-mcp-config", ["two"]),
                new PieceIdEntry("p3", BuildYourMarket, "bym-mcp-host", ["host"]),
            ]);
    }

    [TearDown]
    public void TearDown() => _folder.Dispose();

    [Test]
    public void EachBox_ShowsItsPiecesTime() =>
        Assert.That(Built().AllNodes.Single(node => node.Name == "bym-mcp-identity").Time.Text, Is.EqualTo("You 0.5 h · Sessions 2.0 h"));

    [Test]
    public void AnObjectivesTime_IsTheSumOfItsPieces() =>
        Assert.That(Built().AllObjectives.Single(each => each.Objective?.Number == "1.2").Time.Text, Is.EqualTo("You 0.5 h · Sessions 3.0 h"));

    [Test]
    public void ThePhases_AndTheTimeOnNoPiece_AddUpToTheProject()
    {
        ProjectViewModel view = Built();
        TimeSpent sum = view.Phases.Aggregate(view.TimeOnNoPiece, (time, phase) => time.Plus(phase.Time));

        Assert.Multiple(() =>
        {
            Assert.That(view.Time.Text, Is.EqualTo("You 0.6 h · Sessions 4.0 h"));
            Assert.That(view.TimeOnNoPiece.Text, Is.EqualTo("You 0.1 h · Sessions 0.0 h"));
            Assert.That(sum.MachineHours, Is.EqualTo(view.Time.MachineHours).Within(1e-9));
            Assert.That(sum.AttendedHours, Is.EqualTo(view.Time.AttendedHours).Within(1e-9));
        });
    }

    [Test]
    public void NewTotals_ShowOnTheViewAlreadyOpen()
    {
        TimeTotals later = _totals;
        _totals = TimeTotals.None;
        ProjectViewModel view = Built();
        PieceNodeViewModel box = view.AllNodes.Single(node => node.Name == "bym-mcp-identity");
        List<string?> raised = [];
        box.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        _totals = later;
        view.ShowTimes();

        Assert.That(box.Time.Text, Is.Not.Empty);
        Assert.That(raised, Does.Contain(nameof(PieceNodeViewModel.Time)));
    }

    private ProjectViewModel Built()
    {
        ProjectFileReading reading = WriteBuildYourMarket(_folder);

        return ProjectViewModel.Build(reading, PiecesOfWork.Build(reading, _ => null, BuildYourMarketBoard(), BuildYourMarketLinks()),
            LinksOn(BuildYourMarketLinks(), BuildYourMarketBoard()), [], _views.Settings, _views.Actions with { Times = () => _totals });
    }
}
