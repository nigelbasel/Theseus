namespace Theseus.Infrastructure.Platform.Edge;

/// <summary>
/// A profile folder Edge runs with. Edge exits at once, having done nothing, when another Edge still holds the profile, and
/// one that was ended can hold it for a moment after its process has gone.
/// </summary>
/// <param name="folder">The profile's folder.</param>
public sealed class EdgeProfile(string folder)
{
    /// <summary>The file in the profile that Edge keeps open while it holds it.</summary>
    public const string LockFile = "lockfile";

    private static readonly TimeSpan BetweenLooks = TimeSpan.FromMilliseconds(50);

    /// <summary>Whether an Edge holds it now.</summary>
    public bool IsHeld
    {
        get
        {
            try
            {
                using FileStream opened = new(Path.Combine(folder, LockFile), FileMode.Open, FileAccess.ReadWrite, FileShare.None);

                return false;
            }
            catch (Exception absent) when (absent is FileNotFoundException or DirectoryNotFoundException)
            {
                return false;
            }
            catch (Exception held) when (held is IOException or UnauthorizedAccessException)
            {
                return true;
            }
        }
    }

    /// <summary>Waits until no Edge holds it.</summary>
    /// <returns>False when one still holds it after the longest wait.</returns>
    public async Task<bool> WhenLetGoAsync(TimeSpan longest, CancellationToken cancellation)
    {
        long started = Environment.TickCount64;

        while (IsHeld)
        {
            if (Environment.TickCount64 - started > longest.TotalMilliseconds)
            {
                return false;
            }

            await Task.Delay(BetweenLooks, cancellation).ConfigureAwait(false);
        }

        return true;
    }
}
