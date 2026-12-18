using System.Text.Json.Serialization;

namespace Theseus.Model.Primitives;

/// <summary>A project's id: opaque, given once, and never shown.</summary>
[JsonConverter(typeof(ProjectIdJsonConverter))]
public sealed record ProjectId
{
    /// <summary>Makes the value; throws <see cref="ArgumentException"/> for text that cannot name a file.</summary>
    public ProjectId(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);

        if (!value.All(letter => char.IsAsciiLetterOrDigit(letter) || letter == '-'))
        {
            throw new ArgumentException($"'{value}' is not a project's id.", nameof(value));
        }

        Value = value;
    }

    /// <summary>The id as stored.</summary>
    public string Value { get; }

    /// <inheritdoc />
    public override string ToString() => Value;
}
