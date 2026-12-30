using System.Globalization;

namespace Theseus.Model.Locks;

/// <summary>A queued request that has been granted, for telling the session that queued it.</summary>
/// <param name="Token">The ticket, which the session runs its command with.</param>
/// <param name="Lock">What it was granted, as asked.</param>
/// <param name="Command">The command it said it would run.</param>
/// <param name="ReservedUntilUtc">When the grant passes to the next in line if nothing has taken it up.</param>
public sealed record LockGrantNotice(
    string Token,
    string Card,
    string SessionId,
    string Lock,
    string Purpose,
    string? Command,
    DateTimeOffset GrantedUtc,
    DateTimeOffset ReservedUntilUtc)
{
    /// <summary>The hidden scenario it is for, whose command Theseus does not keep, or null.</summary>
    public string? Scenario { get; init; }

    private string Run => Scenario is { } scenario
        ? $"--scenario \"{scenario}\" -- <the command you queued for>"
        : $"-- {Command ?? "<the command you queued for>"}";

    public string Text
    {
        get
        {
            int minutes = (int)Math.Round((ReservedUntilUtc - GrantedUtc).TotalMinutes);
            string by = ReservedUntilUtc.ToString("d MMM HH:mm 'UTC'", CultureInfo.InvariantCulture);

            return $"Theseus has granted your queued request for the {Lock} lock ({Purpose}). Start it now, in a background call: " +
                   $"ndc-test-lock.sh run --token {Token} {Run}. " +
                   $"You have {minutes} minutes, until {by}; after that the grant passes to the next in line and you must queue again, so ignore this if that time is past.";
        }
    }
}
