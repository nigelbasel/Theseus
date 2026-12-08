using System.Diagnostics;
using System.IO.Pipes;
using Theseus.Launcher;

namespace Theseus.Tests.Messaging;

/// <summary>
/// A tab whose ticket Theseus never answers gives up after its patience, and says what it was waiting for, rather than
/// sitting blank for ever.
/// </summary>
[TestFixture]
public class LauncherPipeClientPatienceTests
{
    [Test]
    public async Task ATicketTheseusNeverAnswers_GivesUpAfterItsPatience_AndSaysWhatItWaitedFor()
    {
        string pipeName = $"Theseus.Tests.{Guid.NewGuid():N}";
        await using NamedPipeServerStream silent = new(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        Task accepted = silent.WaitForConnectionAsync();
        using LauncherPipeClient client = LauncherPipeClient.Connect(pipeName, TimeSpan.FromSeconds(10));
        await accepted;
        using StreamReader heard = new(silent, leaveOpen: true);
        Task<string?> hello = heard.ReadLineAsync();
        StringWriter said = new StringWriter();
        TextWriter before = Console.Error;
        Console.SetError(said);
        Stopwatch waited = Stopwatch.StartNew();

        try
        {
            Assert.That(client.Redeem("t-1", 4242, TimeSpan.FromMilliseconds(300)), Is.Null);
        }
        finally
        {
            Console.SetError(before);
        }

        Assert.That(await hello, Does.Contain("t-1"), "the hello reached Theseus, which then said nothing");
        Assert.That(waited.Elapsed, Is.LessThan(TimeSpan.FromSeconds(5)));
        Assert.That(said.ToString(), Does.Contain("Theseus did not answer within 0.3 s").And.Contain("waiting for this tab's launch specification"));
    }
}
