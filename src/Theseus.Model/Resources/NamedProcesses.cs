namespace Theseus.Model.Resources;

/// <summary>The processes running one program, labelled the way the board shows them: the name, then how many run.</summary>
public sealed class NamedProcesses(IGrouping<string, ProcessCounters> group)
{
    public string Label => group.Count() == 1 ? group.Key : $"{group.Key} ×{group.Count()}";

    public long PrivateBytes => group.Sum(process => process.PrivateBytes);

    public IEnumerable<ProcessCounters> Processes => group;
}
