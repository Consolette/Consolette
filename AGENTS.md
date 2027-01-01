# For everyone who changes this project

These rules are for people and for coding agents alike. Read [Contributing](CONTRIBUTING.md) for the setup and [How to add a component](docs/NEW_COMPONENT.md) before you write a new one.

## Before you start

```bash
git config core.hooksPath .githooks
dotnet build Consolette.slnx -c Release
```

The hook runs `tools/check.sh` before every commit: formatting, unit tests, real terminals in several sizes, every example in the documents and on the website.

## Tests

- **Every new feature comes with tests.** A feature without a test is not finished. This holds for the library, for `cui`, for the showcase and for the scripts in `tools/`.
- A bug fix comes with a test that fails without the fix.
- Test what a user sees: compare the whole text with `Shown.Is("""…""", component)`. Try a narrow window, no data, one item, extreme values, long words and wide characters too.
- Never delete, skip or loosen a test to get a green run. When the behaviour changes on purpose, change the test and say so in the commit.
- A test that fails only sometimes has found a bug. Find it.

## Code

- One component is two files: `X.cs` and `XStyle.cs`. No file of the library has more than 850 lines, except the ones that a script in `tools/` writes.
- One thing has one name everywhere. The table is in [How to add a component](docs/NEW_COMPONENT.md).
- Examples, tests and documents use English names of people and towns, such as Ann, Evan, London and Leeds.
- Nobody has to give a size. A component works from 1 to 200 columns.
- Every public member has a `/// <summary>` of one or two short sentences.
- The library has no dependencies, uses no reflection except where it says so, and works with trimming and Native AOT.
- What is not used must cost nothing: no work and no big objects in static fields, make them at the first use.
- A native program carries only what it uses, and `tests/size/size_check.py` watches it. So the core that every program needs (texts, rows, themes, output, `Table`) works with the methods of `List` and `Array`, not with LINQ, and it does not ask types for their members outside of `Features.Reflection`.
- Every text that the library shows goes through `Said("…")`. [WORDS.md](docs/WORDS.md) lists them all.
- `tools/format.sh` formats the code. A warning stops the build.

## Commits

The messages follow [Conventional Commits](https://www.conventionalcommits.org/en/v1.0.0/). The release notes are made from them, so write them for a person who uses the library.

```text
<type>(<scope>): <what the commit does>

- <one thing that was done>
- <another thing>

<footer>
```

For example:

```text
feat(table): group rows and show totals

- add GroupBy with a head for every group
- add Totals for the columns with numbers
- keep the head visible when a grid scrolls

Closes #42
```

| Type | For | In the release notes | Version |
|---|---|---|---|
| `feat` | something new for users | ⭐ New | minor |
| `fix` | a bug | 🐛 Fixed | patch |
| `perf` | the same, but faster or smaller | ⚡ Faster and smaller | patch |
| `docs` | documents, examples and the website | 📚 Documents | – |
| `refactor` | other code, same behaviour | – | – |
| `test` | only tests | – | – |
| `build`, `ci` | packages, scripts, GitHub Actions | – | – |
| `style`, `chore` | formatting, everything else | – | – |
| `revert` | takes a commit back | ⏪ Taken back | patch |

- The title is in English, starts with a verb (`add`, not `added`), has no capital at the beginning and no period at the end, and at most 72 characters.
- The scope is the part of the project: `table`, `chart`, `input`, `layout`, `theme`, `live`, `cli`, `showcase`, `site`. Leave it out when the change touches everything.
- After an empty line comes a list of what was done, one line for each thing, at most 72 characters wide. Say why when the reason is not obvious.
- One commit does one thing. Code, its tests and its documents belong together.
- A change that breaks programs has a `!` after the type, and a footer `BREAKING CHANGE: <what to write instead>`. It makes a new major version, before 1.0 a new minor version. The same commit says in [docs/MIGRATION.md](docs/MIGRATION.md) what to do, with the old and the new code. Without that part there is no release.
- Every commit builds and is green. A hook checks the message too. Never use `--no-verify`.

## Versions

Consolette follows [Semantic Versioning](https://semver.org). The commits since the last release decide the next version.

```bash
python3 tools/release_notes.py   # what the next release would say
tools/release.sh                 # proposes the version, shows the notes, asks, makes the release
```

`tools/release.sh` writes `CHANGELOG.md` and the version, sends the commit to `main` and sets the tag. GitHub then builds the files, publishes the release with its notes and sends it to nuget.org, Homebrew and winget. Nobody writes a version by hand, and in the changelog only what stands below `## Next`: a few words about what matters most, which come first in the notes. Only a maintainer makes a release, see [Contributing](CONTRIBUTING.md#a-release).

## Before you push

- `main` is always green. `tools/ship.sh` sends a commit to the branch `try` first, waits for GitHub and moves `main` only when Linux and Windows are green.
- Look at what you changed in a real terminal, not only at the tests.
