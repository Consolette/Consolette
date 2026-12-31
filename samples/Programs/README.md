# Programs to copy

Five programs that are useful as they are. Each one is a single file with fewer than 100 lines and needs only Consolette. Take the file you like, start it, and change what you need.

| File | What it does | Start it |
|---|---|---|
| [chat.cs](chat.cs) | Talks to an AI model. The answer comes word by word, with tables and code. | `dotnet run chat.cs` |
| [dashboard.cs](dashboard.cs) | Shows numbers that move in the whole window: cards, a chart and a table. | `dotnet run dashboard.cs` |
| [setup.cs](setup.cs) | Asks for settings page by page and writes them into a JSON file. | `dotnet run setup.cs` |
| [deploy.cs](deploy.cs) | Tests, builds and puts a program online. When a step fails, the old version is online again. | `dotnet run deploy.cs --practice` |
| [logs.cs](logs.cs) | Reads a log while it grows. The key / filters while you type, and Enter shows all lines of an entry. | `dotnet run logs.cs app.log` |

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) and nothing else: the first line of a file gets the library. `dashboard.cs` and `logs.cs` need version 0.2 of it.

## Make it yours

- **chat.cs**: The words after the name of the file are the address of a server and the name of a model. A model of your own takes the place of `Answer(…)`.
- **dashboard.cs**: `Read()` is called once a second. Ask your database or your server there.
- **setup.cs**: One line for each question. The name of a question is its name in the file.
- **deploy.cs**: One `.Add(…)` for each step, and `.Undo(…)` says how it is taken back.
- **logs.cs**: `Entry` knows how a line begins. Add the words that your log uses for its levels.

## In this folder

Here the programs run with the library of this repository, because of `Directory.Build.targets`. A copy anywhere else gets the package from nuget.org.

`python3 tests/docs/check_programs.py` compiles every program and uses it the way a person does, with keys and in a real window. It runs before every commit, so please add a case for what you change.
