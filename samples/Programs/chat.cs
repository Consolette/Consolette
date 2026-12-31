#:package Consolette@*

// A chat with an AI model. The answer comes word by word, Ctrl+C stops it, Esc ends the program.
//   dotnet run chat.cs                                        shows an example, nobody is asked
//   dotnet run chat.cs http://localhost:11434/v1 llama3.3     asks this model on this server
// It works with every server that knows "chat completions". When it needs a key, put it into CHAT_KEY.

using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Nodes;
using Consolette;

UI.CatchErrors();
using var web = new HttpClient { Timeout = Timeout.InfiniteTimeSpan }; // some models think for a long time
var talk = new JsonArray();
var answer = new StringBuilder();
var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, press) =>
{
    press.Cancel = !stop.IsCancellationRequested; // the first Ctrl+C stops the answer, a second one the program
    stop.CancelAsync();
};

UI.Muted("/new begins again, /copy takes the last answer, Ctrl+J is a new line, Esc ends");
// The key ↑ brings back what you have asked, also tomorrow: History() keeps it in a file of your user account.
while (new TextArea("You").EnterSends().Required().History("chat").TryAsk(out string? text))
{
    switch (text)
    {
        case "/new": talk.Clear(); UI.Muted("(the model has forgotten everything)"); break;
        case "/copy": UI.Muted(answer.Length > 0 && UI.Copy($"{answer}") ? "(copied)" : "(nothing was copied)"); break;
        default: await Ask(text); break;
    }
}

async Task Ask(string text)
{
    talk.Add(Message("user", text));
    answer.Clear();
    stop = new CancellationTokenSource();
    IAsyncEnumerable<string> pieces = args.Length == 0 ? Example(stop.Token)
        : Answer(args[0], args.ElementAtOrDefault(1) ?? "default", stop.Token);
    Console.WriteLine();
    try { await UI.Markdown(pieces.Select(piece => { answer.Append(piece); return piece; })); }
    catch (OperationCanceledException) { UI.Muted("(stopped)"); }
    catch (Exception error) { UI.Error(error.Message); }
    Console.WriteLine();

    if (answer.Length > 0) talk.Add(Message("assistant", answer.ToString()));
    else talk.RemoveAt(talk.Count - 1); // nobody has answered, so the question is not part of the talk
}

static JsonNode Message(string role, string text) => new JsonObject { ["role"] = role, ["content"] = text };

// Asks the server and gives out its answer piece by piece. A model that you have in the program can stand here too.
async IAsyncEnumerable<string> Answer(string server, string model, [EnumeratorCancellation] CancellationToken stop)
{
    var question = new JsonObject { ["model"] = model, ["stream"] = true, ["messages"] = talk.DeepClone() };
    using var request = new HttpRequestMessage(HttpMethod.Post, server.TrimEnd('/') + "/chat/completions")
    {
        Content = new StringContent(question.ToJsonString(), Encoding.UTF8, "application/json"),
    };
    if (Environment.GetEnvironmentVariable("CHAT_KEY") is { } key) request.Headers.Authorization = new("Bearer", key);
    using var response = await web.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, stop);
    if (!response.IsSuccessStatusCode) throw new HttpRequestException(await response.Content.ReadAsStringAsync(stop));

    await foreach (var news in SseParser.Create(await response.Content.ReadAsStreamAsync(stop)).EnumerateAsync(stop))
    {
        if (news.Data == "[DONE]") yield break;
        if (JsonNode.Parse(news.Data)?["choices"] is not JsonArray { Count: > 0 } choices) continue;
        if (choices[0]?["delta"]?["content"] is { } piece) yield return piece.ToString();
    }
}

// What stands here while there is no server.
static async IAsyncEnumerable<string> Example([EnumeratorCancellation] CancellationToken stop)
{
    const string text = """
        This is an example, no model was asked. **Markdown** gets its form while it comes:

        | City | Orders |
        |---|---:|
        | London | 412 |
        | Leeds | 186 |

        ```csharp
        new BarChart().Add("London", 412).Add("Leeds", 186).Print();
        ```

        Start me with the address of a server and the name of a model, and that one answers.
        """;
    foreach (string word in text.Split(' '))
    {
        await Task.Delay(30, stop);
        yield return word + " ";
    }
}
