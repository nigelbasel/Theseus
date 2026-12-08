using Theseus.App.ViewModels;

namespace Theseus.Tests.Performance;

/// <summary>
/// The refresh's projects step as the window's thread pays for it: a shell over a copy of the fixture, with no live
/// session, whose step reads untimed before each run, so only what it applies on the window's thread is timed.
/// </summary>
internal sealed class ProjectsStepMeasure : IDisposable
{
    private readonly StagedShell _shell;
    private readonly IReadingStep _step;
    private Action _apply = () => { };

    public ProjectsStepMeasure(DataFolderPaths paths)
    {
        _shell = new StagedShell(paths);
        _step = _shell.Shell.Reconcile.Steps.OfType<IReadingStep>().Single(step => step.Name == "projects");
    }

    /// <summary>The measure: each run applies a reading made untimed just before it.</summary>
    public Measure Measure(string name) => new(name, () => _apply()) { Before = () => _apply = _step.Prepare()() };

    public void Dispose() => _shell.Dispose();
}
