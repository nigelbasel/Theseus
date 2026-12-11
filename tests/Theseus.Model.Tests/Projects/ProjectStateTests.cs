using System.Text.Json;
using NUnit.Framework;
using Theseus.Model.Persistence;
using Theseus.Model.Primitives;
using Theseus.Model.Projects;

namespace Theseus.Tests.Projects;

[TestFixture]
public sealed class ProjectStateTests
{
    private static readonly ProjectState _full = new(new ProjectId("p-1"), "shop", "The shop")
    {
        Kit = "method-v0.2",
        PrimaryBranch = "owner/shop",
        BeforeKit = ["old"],
        Intro = "Intro",
        EarliestDate = new DateOnly(2026, 1, 1),
        NextId = 9,
        History = [new HistoryEntry(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero), "owner", ProjectChangeKind.Renamed, "The shop")],
        Sections =
        [
            new Note("Objective", "Sell"),
            new Rounds([new PlanRound(1, "One", new DateOnly(2026, 1, 1), "Why", "owner")]) { After = "After rounds" },
            new Phase("p1", 1, "Build")
            {
                IsLater = true,
                ExitGate = "It sells",
                Intro = "Phase prose",
                Objectives =
                [
                    new Objective("o2", "1.1", "Sell")
                    {
                        IsLater = true,
                        Round = 2,
                        Pipelines = [PipelineKind.Feature, PipelineKind.Bug],
                        Intro = "Objective prose",
                        Criteria = [new Criterion("c3", "It sells") { IsMet = true, Evidence = "PR 1", Waiting = "work: this", After = "Criterion prose" }],
                        Members = [new Member("m4", "seller", "seller", "none", "shop") { What = "sells" }],
                        Duties = ["**Duty:** one"],
                        Outro = "After prose",
                    },
                ],
            },
            new Decisions([new Decision("2026-01-01", "Begin", "owner") { AsWritten = "| x |" }]) { Before = "Before", After = "After" },
        ],
    };

    [Test]
    public void EverythingKept_SurvivesBeingStoredAndReadAgain()
    {
        string stored = JsonSerializer.Serialize(_full, TheseusJson.Readable);
        ProjectState read = JsonSerializer.Deserialize<ProjectState>(stored, TheseusJson.Readable)!;

        Assert.Multiple(() =>
        {
            Assert.That(JsonSerializer.Serialize(read, TheseusJson.Readable), Is.EqualTo(stored));
            Assert.That(read.Id, Is.EqualTo(_full.Id));
            Assert.That(read.Sections.Select(section => section.GetType()), Is.EqualTo(_full.Sections.Select(section => section.GetType())));
        });
    }

    [Test]
    public void NothingStored_IsLeftAtItsDefaultByTheExample()
    {
        string stored = JsonSerializer.Serialize(_full, TheseusJson.Readable);

        Assert.That(stored, Does.Not.Contain("null").And.Not.Contain("\"\"").And.Not.Contain("[]").And.Not.Contain("false"));
    }
}
