namespace Theseus.Model.Stopping;

/// <summary>
/// What a stop actually set in motion, as the board says it. A session that has been asked has not yet been told: the
/// request waits until its next turn ends, so saying it has stopped would be ahead of the facts.
/// </summary>
/// <param name="Asked">Sessions asked, to stop when their turns end.</param>
/// <param name="Waiting">Sessions waiting on the user first, now in front.</param>
/// <param name="Unreached">Idle sessions that could not be typed into.</param>
/// <param name="Blocked">Idle sessions in a terminal running as administrator.</param>
/// <param name="Interrupted">Sessions interrupted mid-turn and handed the request.</param>
/// <param name="Underway">Sessions that already have their stops and are finishing them.</param>
/// <param name="HeldBack">Stops held back when the board opened.</param>
public sealed record StopsInMotion(int Asked, int Waiting, int Unreached, int Blocked, int Interrupted, int Underway, int HeldBack)
{
    /// <summary>The sentence the status bar shows.</summary>
    public string Text => Said();

    private string Said()
    {
        if (Asked == 0 && Unreached == 0 && Blocked == 0 && Interrupted == 0 && Underway == 0 && HeldBack == 0)
        {
            return "Nothing to stop.";
        }

        List<string> said = new List<string>();

        if (HeldBack > 0)
        {
            said.Add(HeldBack == 1
                ? "That stop was held back when the board opened. Close them finishes it, with every other held-back stop."
                : $"{HeldBack} of these stops were held back when the board opened. Close them finishes every held-back stop.");
        }

        if (Underway == 1)
        {
            said.Add("That session already has its stop and is finishing it; it closes once it has handed over and gone quiet.");
        }
        else if (Underway > 1)
        {
            said.Add($"{Underway} sessions already have their stops and are finishing them; each closes once it has handed over and gone quiet.");
        }

        if (Interrupted == 1)
        {
            said.Add("One session was interrupted mid-turn and handed the request.");
        }
        else if (Interrupted > 1)
        {
            said.Add($"{Interrupted} sessions were interrupted mid-turn and handed the request.");
        }

        if (Asked == 1)
        {
            said.Add("One session will be asked to write its handoff and exit when its turn ends.");
        }
        else if (Asked > 1)
        {
            said.Add($"{Asked} sessions will be asked to write their handoffs and exit as their turns end.");
        }

        if (Waiting > 0)
        {
            said.Add($"{Waiting} of them is waiting on you first, and is now in front.");
        }

        if (Unreached > 0)
        {
            said.Add($"{Unreached} idle session(s) could not be typed into, so nothing has started their "
                     + "turn. The request is written and waiting: open the tab and press Enter.");
        }

        if (Blocked > 0)
        {
            said.Add($"{Blocked} idle session(s) are in a terminal running as administrator, which Windows "
                     + "will not let Theseus type into. The request is written: open the tab and press Enter.");
        }

        return string.Join(" ", said);
    }
}
