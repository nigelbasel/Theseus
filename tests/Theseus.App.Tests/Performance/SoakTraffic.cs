using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;

namespace Theseus.Tests.Performance;

/// <summary>
/// The factory's traffic against a soak rig until a deadline: sessions calling tools, a lock queue taking turns, and
/// headless runs started one after another, every call timed.
/// </summary>
internal sealed class SoakTraffic(HttpClient client, int port, SoakProfile profile, SoakLatencies latencies, DateTime until)
{
    private long _lastRelease = Stopwatch.GetTimestamp();

    /// <summary>Every session, poller and the headless loop, running until the deadline.</summary>
    public IReadOnlyList<Task> Start(SoakHeadless headless) =>
    [
        .. Enumerable.Range(0, profile.Sessions).Select(Session),
        .. Enumerable.Range(0, profile.LockPollers).Select(Poller),
        Headless(headless),
    ];

    private async Task Session(int session)
    {
        string url = $"http://localhost:{port}/mcp/soak-session-{session}";
        int call = session;
        await Task.Delay(TimeSpan.FromMilliseconds(Random.Shared.Next((int)profile.CallEvery.TotalMilliseconds)));

        while (DateTime.UtcNow < until)
        {
            (string tool, JsonObject arguments) = (call++ % 10) switch
            {
                0 => ("record_decision", new JsonObject { ["decision"] = $"Soak decision {call}", ["by"] = "Soak" }),
                3 or 7 => ("locks", new JsonObject()),
                _ => ("whoami", new JsonObject()),
            };
            await Timed(url, $"tool {tool}", ToolCall(tool, arguments, call));
            await Task.Delay(profile.CallEvery);
        }
    }

    private async Task Headless(SoakHeadless headless)
    {
        int run = 0;

        while (DateTime.UtcNow < until)
        {
            Task submitted = headless.SubmitAsync(run++);
            await Task.WhenAny(submitted, Task.Delay(profile.HeadlessEvery));
            await Task.Delay(profile.HeadlessEvery);
        }
    }

    private async Task Poller(int poller)
    {
        string url = $"http://localhost:{port}/locks/";

        while (DateTime.UtcNow < until)
        {
            JsonNode asked = await Timed(url + "request", "lock request",
                $$"""{"lock":"tests","who":"soak-poller-{{poller}}","purpose":"soak","mode":"process"}""");
            string token = asked["token"]?.GetValue<string>() ?? string.Empty;
            string status = asked["status"]?.GetValue<string>() ?? string.Empty;

            while (status == "waiting" && DateTime.UtcNow < until)
            {
                await Task.Delay(profile.PollEvery);
                status = (await Timed(url + "check", "lock check", $$"""{"token":"{{token}}"}"""))["status"]?.GetValue<string>() ?? string.Empty;
            }

            if (status != "granted")
            {
                continue;
            }

            latencies.Add("grant after release", Stopwatch.GetElapsedTime(Interlocked.Read(ref _lastRelease)).TotalMilliseconds);
            await Timed(url + "attach", "lock attach", $$"""{"token":"{{token}}","pid":{{Environment.ProcessId}}}""");
            await Task.Delay(profile.HolderFor);
            await Timed(url + "finish", "lock finish", $$"""{"token":"{{token}}","exit":0}""");
            Interlocked.Exchange(ref _lastRelease, Stopwatch.GetTimestamp());
        }
    }

    private async Task<JsonNode> Timed(string url, string name, string body)
    {
        long started = Stopwatch.GetTimestamp();

        try
        {
            using HttpResponseMessage response = await client.PostAsync(url, new StringContent(body, Encoding.UTF8, "application/json"));
            string text = await response.Content.ReadAsStringAsync();

            return JsonNode.Parse(text) ?? new JsonObject();
        }
        catch (Exception failure) when (failure is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            latencies.Add($"{name} failed", Stopwatch.GetElapsedTime(started).TotalMilliseconds);

            return new JsonObject();
        }
        finally
        {
            latencies.Add(name, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        }
    }

    private static string ToolCall(string tool, JsonObject arguments, int id) => new JsonObject
    {
        ["jsonrpc"] = "2.0",
        ["id"] = id,
        ["method"] = "tools/call",
        ["params"] = new JsonObject { ["name"] = tool, ["arguments"] = arguments },
    }.ToJsonString();
}
