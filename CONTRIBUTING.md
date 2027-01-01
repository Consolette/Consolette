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

The first line turns on the checks before every commit: formatting, unit tests, real terminals in several sizes, a program in the browser when there is a Chrome and the commit can have changed it, and every example in the README and on the website. They need two or three minutes. One that hangs ends after 20 minutes and says where it waited; `CONSOLETTE_CHECK_LIMIT` changes this time, in seconds. `tools/check.sh` runs them without a commit, `tools/format.sh` formats the code.

Tests do not see if a picture flickers. `dotnet run --project samples/Consolette.TryOut -c Release` leads you through eight short tries in your own terminal and writes the result into a file. That file helps a lot in a report about a terminal that we do not have.

- [How to add a component](docs/NEW_COMPONENT.md) lists the parts it needs.
- Every new feature comes with tests, and every repair with a test that fails without it.
- Commit messages follow [Conventional Commits](AGENTS.md#commits). A hook checks them, and the release notes are made from them.
- [AGENTS.md](AGENTS.md) has all rules for the code, also for coding agents.
- Nobody should have to give a size. A component finds out by itself how much room there is, and works from 1 to 200 columns.
- What a user writes should read like a sentence. When you need a comment to explain a call, the call needs a better name.
- Speed counts. `dotnet run --project benchmarks/Consolette.Benchmarks -c Release -- quick` shows in a few seconds whether something got slower.
- The library has no dependencies, and it works with trimming and native AOT.
- [Decisions](docs/DECISIONS.md) says why things are the way they are.

## A release

Only a maintainer makes one, with `tools/release.sh`. Before anything happens it shows what will happen, and asks:

1. **The version, and why.** "Version 0.2.0, after 0.1.0: 2 changes break programs, 41 are new and 105 repair something." Say yes, or write another version.
2. **The notes.** They are made from the commit messages. A few words of your own about what matters most stand in `CHANGELOG.md` below `## Next`, and they come first.
3. **The way from the version before.** When something breaks programs, [docs/MIGRATION.md](docs/MIGRATION.md) needs a part such as `## From 0.1 to 0.2` with the old and the new code. Without it there is no release.

After a yes it writes the changelog and the version, sends the commit to `main` and sets a tag. GitHub does the rest: it builds the command `cui` for every system, tries it with Homebrew, copies the migration guide to the [wiki](https://github.com/Consolette/Consolette/wiki/Migration-guide), publishes the release with its notes, and sends

- the packages `Consolette` and `Consolette.Logging` to nuget.org,
- the formula to [homebrew-tap](https://github.com/Consolette/homebrew-tap),
- the files for winget, after Windows has installed them, as a pull request to [Microsoft](https://github.com/microsoft/winget-pkgs), who takes them after some hours or days.

`python3 tests/package/package_check.py` makes the packages on your computer and installs them into a new project, without publishing anything.

Four things have to be set once:

1. On nuget.org, under your name and **Trusted Publishing**, a policy with the repository owner `Consolette`, the repository `Consolette` and the workflow file `release.yml`. No key is stored.
2. On GitHub the name of that nuget.org account: `gh variable set NUGET_USER --body <name>`.
3. A deploy key with write access in `homebrew-tap`, and its private half as the secret `HOMEBREW_TAP_KEY` of this repository. It can only write there.
4. For winget a [classic token](https://github.com/settings/tokens/new?scopes=public_repo&description=Consolette%20winget) with nothing but `public_repo`: `gh secret set WINGET_TOKEN`. Other tokens cannot open a pull request at Microsoft. It can write into every public repository of its owner, so only the last step of the job `winget` gets it. Before the first version is taken, the owner also accepts Microsoft's license agreement, in a comment that a bot asks for. Without the token the release is as good, and the summary of the job says how to send the files from your computer.

"Run workflow" on the page of `release.yml` is a rehearsal: it builds and tries everything, signs in to nuget.org, tries the keys for Homebrew, the wiki and winget, installs the last release with winget, and publishes nothing. Start one after you set a new key.

GitHub has few computers with macOS. When the job `mac` gets none for 15 minutes it ends and nothing is published. "Re-run failed jobs" goes on from there.

## The website

```bash
dotnet run --project samples/Consolette.Showcase -c Release -- --site site
```

Then open `site/index.html`. `docs/SHELLS.md` and every file in `docs/pages` become pages of it. With the playground, which runs the library in the browser, it needs one program more and a web server:

```bash
dotnet publish samples/Consolette.Web -c Release -o artifacts/program
dotnet run --project samples/Consolette.Showcase -c Release -- --site site --program artifacts/program
python3 -m http.server --directory site --bind 127.0.0.1
```

The live dashboards are in `samples/Consolette.Playground/Dashboards`, and what reads their real numbers is in `samples/Consolette.Showcase/Dashboards`. The website joins both into one file that people can copy. `tests/docs/check_dashboards.py` compiles these files and uses them in a terminal.

The programs to copy are in [`samples/Programs`](samples/Programs/README.md), each one is a single file with fewer than 100 lines. `python3 tests/docs/check_programs.py` uses them like a person in a terminal, and `python3 tests/docs/check_programs.py logs` only one of them.

"All options" on the page of a component, the reference and the Markdown for an AI (`llms.txt`) are read from the library and its comments. `samples/Consolette.Showcase/Catalog/Reference/OptionPlaces.cs` says on which page a class stands. The website follows `main`, so it marks what the published package does not have yet: `--released <file>` takes the `Consolette.xml` of that package, and `pages.yml` gets it from nuget.org.

`python3 tests/site/site_check.py site` opens every page in Chrome, wide and narrow, in every theme, and uses it with the keyboard and the mouse. It needs about two minutes and runs on GitHub too.

GitHub publishes the website after every green build of `main` (`pages.yml`).
