namespace Theseus.Model.Resources;

/// <summary>Processes grouped by program name, whatever its case.</summary>
public sealed class ProcessesByName(IEnumerable<ProcessCounters> processes)
{
    public IEnumerable<NamedProcesses> Groups =>
        processes.GroupBy(process => process.Name, StringComparer.OrdinalIgnoreCase).Select(group => new NamedProcesses(group));
}
