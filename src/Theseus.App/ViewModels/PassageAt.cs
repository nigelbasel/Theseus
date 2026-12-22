namespace Theseus.App.ViewModels;

/// <summary>A passage selected in a drawn document.</summary>
/// <param name="Words">Its words, as drawn.</param>
/// <param name="Heading">The heading it is under, or empty.</param>
public sealed record PassageAt(string Words, string Heading);
