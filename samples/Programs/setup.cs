#:package Consolette@*

// Asks for the settings of a program and writes them into "settings.json". Run it again at any time: it begins with
// what is in the file, and Esc changes nothing.
//   dotnet run setup.cs

using System.Text.Json;
using System.Text.Json.Nodes;
using Consolette;

UI.CatchErrors();
const string file = "settings.json";
JsonObject settings;
try
{
    settings = File.Exists(file) ? JsonNode.Parse(File.ReadAllText(file))!.AsObject() : [];
}
catch (Exception error)
{
    UI.Error($"{file} cannot be read. {error.Message}"); // it stays as it is
    return 1;
}

var form = new Form("Set up the shop")
    .Page("Shop")
    .Text("name", "Name", x => x.Required().Default(Now("name", "")))
    .Select("city", "City", ["London", "Leeds", "Durham"], more: x => x.Default(Now("city", "London")))
    .Page("Server")
    .Number("port", "Port", x => x.Range(1024, 65535).Default(Now("port", 8080)))
    .Toggle("https", "HTTPS", on: Now("https", true))
    .Page("Database")
    .Select("database", "Database", ["a file", "a server"], more: x => x.Default(Now("database", "a file")))
    .Text("host", "Its address", x => x.Required().Default(Now("host", "localhost:5432"))).When(HasServer)
    .Password("password", "Password", x => x.Required().Default(Now("password", ""))).When(HasServer)
    .Submit("Save");

if (!form.TryAsk(out FormAnswers? answers))
{
    UI.Info("Nothing was changed");
    return 0;
}

foreach (string name in answers.Names.Where(answers.Has))
    settings[name] = answers[name] switch { bool yes => yes, long number => number, var text => $"{text}" };

using (var stream = File.Create(file))
{
    const UnixFileMode onlyMe = UnixFileMode.UserRead | UnixFileMode.UserWrite; // there can be a password in it
    if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(stream.SafeFileHandle, onlyMe);
    using var writer = new Utf8JsonWriter(stream, new() { Indented = true });
    settings.WriteTo(writer);
}

UI.Ok($"{file} is ready. {answers.Text("name")} runs on port {answers.Number("port")}.");
return 0;

// The value that the file has now.
T Now<T>(string name, T usual) => settings[name] is { } value ? value.GetValue<T>() : usual;

static bool HasServer(FormAnswers answers) => answers.Text("database") == "a server";
