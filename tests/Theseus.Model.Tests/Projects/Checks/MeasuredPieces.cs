using Theseus.Model.Projects;

namespace Theseus.Tests.Projects.Checks;

/// <summary>Pieces of work with passes of review and tests, for the tests of measures.</summary>
internal static class MeasuredPieces
{
    public static PieceOfWork Piece(string name, string card, params CheckPass[] passes) =>
        new(name, card, card, "1.1", "An objective", PipelineKind.Feature, null, false, [])
        {
            Title = $"The {name} step",
            IsCurrentPiece = true,
            Checks = new CheckHistory(passes),
        };

    public static CheckPass At(this CheckPass pass, DateTimeOffset at) =>
        pass with { Review = pass.Review with { AtUtc = at }, Tests = pass.Tests with { AtUtc = at } };
}
