# Help with Consolette

Bug reports, ideas and code are welcome.

## A bug

Open an issue with the smallest program that shows it. The output of `UI.Terminal.Print()` says which terminal you have and what was found about it: please add it. A picture of the window helps when something looks wrong.

## An idea

Tell first what you want to do in your program, then how you would like to write it. A line of code that does not work yet is the best description.

## Code

You need .NET 10 and Python 3, nothing else.

```bash
git config core.hooksPath .githooks
dotnet build Consolette.slnx -c Release
dotnet run --project samples/Consolette.Showcase -c Release
```

The first line turns on the checks before every commit: formatting, unit tests, real terminals in several sizes, and every example in the README and on the website. They need two or three minutes. `tools/check.sh` runs them without a commit, `tools/format.sh` formats the code.

- [How to add a component](docs/NEW_COMPONENT.md) lists the parts it needs.
- A change in `src/` comes with a test that fails without it.
- Nobody should have to give a size. A component finds out by itself how much room there is, and works from 1 to 200 columns.
- What a user writes should read like a sentence. When you need a comment to explain a call, the call needs a better name.
- Speed counts. `dotnet run --project benchmarks/Consolette.Benchmarks -c Release -- quick` shows in a few seconds whether something got slower.
- The library has no dependencies, and it works with trimming and native AOT.
