namespace Theseus.Model.Projects;

/// <summary>What waited for a card's session, taken by a start to tell it.</summary>
/// <param name="CardTitle">What the card is called.</param>
/// <param name="Text">What it is told.</param>
/// <param name="Session">The session the start opened, or the card's last one while none has.</param>
/// <param name="AtUtc">When the start took it, launched, or opened its session, whichever was last.</param>
public sealed record CarriedAnswer(string CardTitle, string Text, string Session, DateTimeOffset AtUtc);
