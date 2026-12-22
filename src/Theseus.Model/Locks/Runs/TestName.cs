using System.Security.Cryptography;
using System.Text;

namespace Theseus.Model.Locks;

/// <summary>A test's full name, with its case when it has cases.</summary>
public sealed record TestName(string Full)
{
    private const int KeyBytes = 8;

    /// <summary>A short hash of the name, so a run of thousands of tests can be kept and compared without their names.</summary>
    public string Key => Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(Full.Trim())).AsSpan(0, KeyBytes)).TrimEnd('=');
}
