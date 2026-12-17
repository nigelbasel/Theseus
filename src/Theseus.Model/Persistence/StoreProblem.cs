namespace Theseus.Model.Persistence;

public sealed record StoreProblem(GuardedFile File, StoreProblemKind Kind, string Detail);
