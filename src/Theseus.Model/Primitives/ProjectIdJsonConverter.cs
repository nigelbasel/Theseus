namespace Theseus.Model.Primitives;

/// <summary>Stores a <see cref="ProjectId"/> as a plain string.</summary>
public sealed class ProjectIdJsonConverter : TextValueJsonConverter<ProjectId>
{
    /// <inheritdoc />
    protected override ProjectId Create(string text) => new(text);

    /// <inheritdoc />
    protected override string Text(ProjectId value) => value.Value;
}
