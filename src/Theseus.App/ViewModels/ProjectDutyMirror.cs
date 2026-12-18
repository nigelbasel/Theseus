using System.IO;
using Theseus.Model.Duties;
using Theseus.Model.Projects;

namespace Theseus.App.ViewModels;

// A project file lists its cards' duties under the objective whose table names each card. A file that cannot be written at
// a look is left, and tried again at the next one: the look runs from a timer on the window's thread.
internal sealed class ProjectDutyMirror(
    Func<IEnumerable<ProjectFileReading>> projects, Func<string, string> titleOf, Func<string, Func<string, string>, string> write)
{
    private readonly Func<IEnumerable<ProjectFileReading>> _projects = projects;
    private readonly Func<string, string> _titleOf = titleOf;
    private readonly Func<string, Func<string, string>, string> _write = write;

    public IReadOnlyList<(string Project, Exception? NotWritten)> Mirror(IReadOnlyList<Duty> live)
    {
        List<(string Project, Exception? NotWritten)> tried = [];

        foreach (ProjectFileReading? reading in _projects().Where(reading => reading.IsReadable && reading.File is not null && reading.Text is not null))
        {
            Dictionary<string, IReadOnlyList<string>> byObjective = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);

            foreach (ProjectObjective objective in reading.File!.Objectives)
            {
                HashSet<string> cards = objective.Workstreams.Select(row => row.Workstream).ToHashSet(StringComparer.OrdinalIgnoreCase);
                IReadOnlyList<string> lines = [.. live.Where(duty => cards.Contains(duty.Card))
                    .OrderBy(duty => _titleOf(duty.Card)).ThenBy(duty => duty.Name)
                    .Select(duty => ProjectDutyLines.Line(duty, _titleOf(duty.Card)))];

                if (lines.Count > 0)
                {
                    byObjective[objective.Number] = lines;
                }
            }

            string text = reading.Text!;

            if (byObjective.Count == 0 && !text.Contains(ProjectDutyLines.Prefix, StringComparison.Ordinal))
            {
                continue;
            }

            if (string.Equals(ProjectDutyLines.Write(text, byObjective), text, StringComparison.Ordinal))
            {
                continue;
            }

            try
            {
                _write(reading.Name, current => ProjectDutyLines.Write(current, byObjective));
                tried.Add((reading.Name, null));
            }
            catch (Exception notWritten) when (notWritten is ProjectEditRefusedException or IOException or UnauthorizedAccessException)
            {
                tried.Add((reading.Name, notWritten));
            }
        }

        return tried;
    }
}
