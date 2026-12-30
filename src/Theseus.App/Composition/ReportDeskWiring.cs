using System.IO;
using Microsoft.Extensions.DependencyInjection;
using Theseus.App.ViewModels;
using Theseus.Model.Abstractions;
using Theseus.Model.Domain;
using Theseus.Model.Links;
using Theseus.Model.Locks;
using Theseus.Model.Persistence;
using Theseus.Model.Projects;
using Theseus.Model.Settings;

namespace Theseus.App.Composition;

/// <summary>What the report desk asks of the shell, the chains, the diagram check and the test runs.</summary>
internal sealed class ReportDeskWiring(ShellViewModel shell, ChainsViewModel chains, Theseus.Model.Markdown.DiagramCheck diagrams, TestRunBook runs)
{
    public ReportDeskShell Shell() => new()
    {
        DiagramFaultsIn = async text =>
        {
            using BusyScope busy = shell.BusyLine.Begin("Checking a report's diagrams…");

            return await diagrams.FaultsInAsync(text, CancellationToken.None);
        },
        Links = () => chains.AllLinks,
        OpenFile = shell.OpenFile,
        Notice = shell.Say,
        TitleOf = key => shell.Board.Card(key)?.Title ?? key,
        AcceptBetweenSteps = chains.AcceptBetweenSteps,
        Confirm = chains.Confirm,
        Reject = chains.Reject,
        ChangeProject = shell.ChangeProjectFromTool,
        InBackground = shell.InBackground,
        PieceEvents = () => shell.PieceEvents,
        Now = () => DateTimeOffset.UtcNow,
        CardOfPiece = (project, slug) => shell.ProjectReadingOf(project)?.File?.Workstreams
            .LastOrDefault(row => string.Equals(row.Slug, slug, StringComparison.OrdinalIgnoreCase))?.Workstream,
        LogFor = shell.LogFor,
        Deliver = shell.Deliver,
        ChecksSummaryOf = shell.ChecksSummaryOf,
        CheckStepOf = key => shell.Board.Card(key) is { } card ? shell.CheckStepOf(card.Workstream) : null,
        ChecksConverged = key => shell.Board.Card(key) is { } card && shell.CheckStepOf(card.Workstream) is { } step
                                 && shell.CheckRecords.Of(step.RecordsFolder).Read().IsConverged,
        ChecksUnsettled = key => shell.Board.Card(key) is { } card && shell.CheckStepOf(card.Workstream) is { } step
            ? shell.CheckRecords.Of(step.RecordsFolder).Read().Unsettled : null,
        ChecksRecorded = key => shell.Board.Card(key) is { } card && shell.CheckStepOf(card.Workstream) is { } step
            ? shell.CheckRecords.Of(step.RecordsFolder).Read().RecordedBesideReported : null,
        RunsOf = runs.Of,
        MemberOf = shell.MemberOf,
        ReadingOf = shell.ProjectReadingOf,
        IsRunning = key => shell.Started(key) && shell.Board.Card(key)?.Run.IsStopping != true,
        RoleOf = key => shell.Board.Card(key)?.Workstream.Role ?? WorkstreamRole.None,
    };
}
