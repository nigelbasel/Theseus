using System.Globalization;

namespace Theseus.Model.Locks;

/// <summary>An amount of memory, written as the owner reads it: gigabytes, to one decimal place.</summary>
public readonly record struct MemorySize(long Bytes)
{
    public const long Gigabyte = 1L << 30;

    public override string ToString() => (Bytes / (double)Gigabyte).ToString("0.0", CultureInfo.InvariantCulture) + " GB";
}
