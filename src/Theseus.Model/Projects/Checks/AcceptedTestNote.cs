namespace Theseus.Model.Projects;

/// <summary>A builder's note, accepted by the reviewer, that a test Theseus found weakened had expected the wrong thing.</summary>
/// <param name="Weakening">What Theseus found, as <see cref="TestWeakening.Text"/> says it.</param>
/// <param name="Why">Why the reviewer accepts it.</param>
public sealed record AcceptedTestNote(string Weakening, string Why);
