using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Theseus.Model.Primitives;

namespace Theseus.Infrastructure.Persistence.Projects;

/// <summary>
/// The text of a project file, with the last line that says which project Theseus wrote it for and lets a change by
/// something else be seen. The line is last because an older Theseus takes the first for the title.
/// </summary>
public sealed partial class ExportedProjectFile
{
    /// <summary>A file's text, as found or as about to be written.</summary>
    public ExportedProjectFile(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        string plain = text.TrimStart('﻿').Replace("\r\n", "\n", StringComparison.Ordinal);
        Match mark = Mark().Match(plain);
        Body = mark.Success ? plain[..mark.Index].TrimEnd('\n') + "\n" : plain;
        Id = mark.Success ? new ProjectId(mark.Groups["id"].Value) : null;
        IsAsWritten = mark.Success && mark.Groups["hash"].Value == Hash;
    }

    /// <summary>The text without its last line.</summary>
    public string Body { get; }

    /// <summary>The project Theseus wrote it for; null when Theseus has not written it.</summary>
    public ProjectId? Id { get; }

    /// <summary>Whether it is just as Theseus wrote it.</summary>
    public bool IsAsWritten { get; }

    /// <summary>The whole text to write for a project.</summary>
    public string For(ProjectId id) => $"{Body.TrimEnd('\n')}\n\n<!-- Written by Theseus, which does not read it back. {id} {Hash} -->\n";

    private string Hash => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Body.TrimEnd('\n'))))[..16];

    [GeneratedRegex(@"\n*<!-- Written by Theseus, which does not read it back\. (?<id>[A-Za-z0-9-]+) (?<hash>[0-9a-f]{16}) -->\s*$")]
    private static partial Regex Mark();
}
