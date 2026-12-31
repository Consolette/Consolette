using System.Diagnostics;
using Consolette.Playground.Dashboards;

namespace Consolette.Showcase.Dashboards;

/// <summary>Asks web addresses whether they answer, all at the same time, and again after a pause.</summary>
/// <param name="services">Whom it asks.</param>
/// <param name="pause">The time between two questions, five seconds when nothing is said.</param>
public sealed class WebQuestions(IReadOnlyList<Service> services, TimeSpan? pause = null) : IDisposable
{
    private readonly HttpClient _client = new() { Timeout = TimeSpan.FromSeconds(5) };
    private Task<IReadOnlyList<Answer>>? _next;

    /// <summary>The answers that are new, one of every service in the same order. Nothing while nobody has answered.</summary>
    public IReadOnlyList<Answer> Read()
    {
        _next ??= AskLater();
        if (!_next.IsCompleted) return [];
        IReadOnlyList<Answer> answers = _next.GetAwaiter().GetResult();
        _next = AskLater();
        return answers;
    }

    /// <summary>Asks all services now.</summary>
    public async Task<IReadOnlyList<Answer>> Ask() => await Task.WhenAll(services.Select(Ask));

    private async Task<IReadOnlyList<Answer>> AskLater()
    {
        await Task.Delay(pause ?? TimeSpan.FromSeconds(5));
        return await Ask();
    }

    private async Task<Answer> Ask(Service service)
    {
        long begin = Stopwatch.GetTimestamp();
        string? problem = null;
        try
        {
            using HttpResponseMessage answer = await _client.GetAsync(new Uri(service.Address), HttpCompletionOption.ResponseHeadersRead);
            if (!answer.IsSuccessStatusCode) problem = $"answer {(int)answer.StatusCode}";
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            problem = e is TaskCanceledException ? "no answer after 5 seconds" : "cannot be reached";
        }

        return new Answer(DateTime.Now, Stopwatch.GetElapsedTime(begin).TotalMilliseconds, problem);
    }

    /// <summary>Ends the connections.</summary>
    public void Dispose() => _client.Dispose();
}
