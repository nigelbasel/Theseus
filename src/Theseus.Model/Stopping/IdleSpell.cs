namespace Theseus.Model.Stopping;

public sealed record IdleSpell(DateTimeOffset IdleSinceUtc, DateTimeOffset SessionStartedUtc, DateTimeOffset? LastWokenUtc)
{
    public static readonly TimeSpan Patience = TimeSpan.FromMinutes(30);

    public const string WakeText =
        "You have been idle for 30 minutes with work unfinished. Carry on if nothing stops you. If your work is done, call "
        + "report_back. If you need the user's answer, ask it with the question tool and ask_owner. Otherwise say what blocks "
        + "you, in a sentence. If you stay idle you will be asked to write your handover and stop.";

    // A turn that ends later than this after a wake did real work, so what follows is a new idle spell.
    private static readonly TimeSpan AnswerWindow = TimeSpan.FromMinutes(10);

    public IdleStep? Next(DateTimeOffset now)
    {
        if (now - IdleSinceUtc < Patience)
        {
            return null;
        }

        if (LastWokenUtc is not { } woken || woken < SessionStartedUtc || IdleSinceUtc > woken + AnswerWindow)
        {
            return IdleStep.Wake;
        }

        return now - woken < Patience ? null : IdleStep.AskToStop;
    }
}
