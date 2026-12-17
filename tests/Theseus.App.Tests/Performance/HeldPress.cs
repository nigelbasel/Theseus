namespace Theseus.Tests.Performance;

/// <summary>How long one press held the window's thread, how long it was allowed, and the processors it began and ended on.</summary>
internal sealed record HeldPress(double Milliseconds, double Allowed, int ProcessorBefore, int ProcessorAfter)
{
    public bool IsWithinBudget => Milliseconds <= Allowed;

    public override string ToString() =>
        FormattableString.Invariant($"{Milliseconds:0} ms of {Allowed:0} allowed, processor {ProcessorBefore} to {ProcessorAfter}");
}
