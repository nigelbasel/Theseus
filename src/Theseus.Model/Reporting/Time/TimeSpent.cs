using System.Globalization;
using Theseus.Model.Attention;

namespace Theseus.Model.Reporting.Time;

public sealed record TimeSpent(double AttendedHours, double MachineHours)
{
    private const string Explanation = "You: its tab or its Theseus window in front of you. Sessions: its sessions working, less time queued for a lock. "
                                       + "All the time recorded; File > Time… has the detail.";

    public TimeSpent(IReadOnlyCollection<TimeFact> facts)
        : this(HoursOf(facts, AttentionKind.Attended), HoursOf(facts, AttentionKind.Machine))
    {
    }

    public static TimeSpent None { get; } = new(0, 0);

    public bool AttendedIsPartlyMeasured { get; init; }

    public string Text => AttendedHours <= 0 && MachineHours <= 0
        ? string.Empty
        : $"You {AttendedText} · Sessions {Hours(MachineHours)}";

    public string ToolTip => AttendedIsPartlyMeasured
        ? $"{Explanation} Some of it falls where your time was not measured, from {MethodBreaks.UnmeasuredSince.ToString("d MMMM yyyy", CultureInfo.InvariantCulture)} until two weeks after that was fixed."
        : Explanation;

    public TimeSpent Plus(TimeSpent other)
    {
        ArgumentNullException.ThrowIfNull(other);

        return new TimeSpent(AttendedHours + other.AttendedHours, MachineHours + other.MachineHours)
        {
            AttendedIsPartlyMeasured = AttendedIsPartlyMeasured || other.AttendedIsPartlyMeasured,
        };
    }

    private string AttendedText => !AttendedIsPartlyMeasured ? Hours(AttendedHours)
        : AttendedHours > 0 ? $"{Hours(AttendedHours)} or more"
        : TimeLabels.NotMeasured;

    private static double HoursOf(IReadOnlyCollection<TimeFact> facts, AttentionKind kind) =>
        facts.Where(fact => fact.Kind == kind).Sum(fact => fact.Hours);

    private static string Hours(double hours) => $"{hours.ToString("0.0", CultureInfo.InvariantCulture)} h";
}
