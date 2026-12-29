namespace Theseus.Model.Launching;

/// <summary>
/// The variables every launched session carries so the lock script can say whose run it is: the Claude session,
/// which owns the run for deadlock detection, and the card, which tells a repeat of the same run.
/// </summary>
public static class SessionEnvironment
{
    public const string SessionVariable = "THESEUS_SESSION_ID";

    public const string CardVariable = "THESEUS_CARD";

    /// <summary>Set to <see cref="LeadValue"/> on the session of a project's lead only, so the method's plugin gives it the lead skill.</summary>
    public const string LeadVariable = "THESEUS_LEAD";

    public const string LeadValue = "1";
}
