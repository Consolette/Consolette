# In your shell

`cui` brings the components of Consolette to zsh, bash, fish and PowerShell. It is one small program
without anything else to install, and it starts in a few milliseconds.

```sh
df -h | cui table --style Rounded
git ls-files | cui tree --style Folders
cui chart api=41 worker=12 db=77 --style Gradient
name=$(cui ask "Your name")
cui confirm "Deploy to production?" && ./deploy.sh
ui_run "Build" make all
```

## Install

macOS and Linux:

```sh
curl -fsSL https://github.com/fihorvat/Consolette/releases/latest/download/install.sh | sh
```

Windows:

```powershell
irm https://github.com/fihorvat/Consolette/releases/latest/download/install.ps1 | iex
```

From the source, with the .NET SDK 10:

```sh
dotnet publish src/Consolette.Cli -c Release -o ~/.local/bin
```

The scripts check the checksum of the file. They write only into one folder: `~/.local/bin` or
`%LOCALAPPDATA%\Programs\cui`. Set `CUI_DIR` for another one.

## Switch on Tab completion and the functions

Add one line to the settings of your shell:

| Shell      | File                         | Line                                                       |
|------------|------------------------------|------------------------------------------------------------|
| zsh        | `~/.zshrc`                   | `eval "$(cui init zsh)"`                                   |
| bash       | `~/.bashrc`                  | `eval "$(cui init bash)"`                                  |
| fish       | `~/.config/fish/config.fish` | `cui init fish \| source`                                  |
| PowerShell | `$PROFILE`                   | `cui init powershell \| Out-String \| Invoke-Expression`   |

In zsh the line goes below `compinit`. With `--keys`, Ctrl+R finds an old command and Alt+C goes to
a folder: `eval "$(cui init zsh --keys)"`.

## Functions for zsh, bash and fish

A program cannot change the folder of your shell or run a function that you wrote. These can:

| Function                                            | What it does                                                        |
|-----------------------------------------------------|---------------------------------------------------------------------|
| `ui_cd [folder]`                                    | choose a folder and go there                                        |
| `ui_history [text]`                                 | find an old command and put it on the command line                  |
| `ui_run "Build" make all`                           | run a command or a function behind a spinner; a failure shows its output |
| `ui_menu "Server" Start "make start" Stop "make stop"` | show a menu and run what is chosen                               |

## Show data

`table`, `list` and `chart` read JSON, JSON lines, CSV, TSV and the columns that commands such as
`df` and `ps` print. You do not have to say which one it is.

```sh
curl -s https://example.com/servers.json | cui table --columns name,cpu:CPU --sort -cpu --limit 10
ps aux | cui table --columns PID,%CPU,COMMAND --sort -%CPU --limit 5
cui table Name,Load api,41 worker,12 --total
du -sk * | cui chart --columns 2,1 --title "Size of folders"
```

`name:Title` gives a column another title, `--sort -name` starts with the largest.

## Charts and days

```sh
cui line 3 7 4 9 12 8 --title Requests
cui line --file load.csv --columns time,cpu,memory
cui gauge CPU=41 Memory=78 --style Arc
cui calendar 2026-12 --mark 2026-12-24=Party
git log --format=%as | sort | uniq -c | awk '{print $2","$1}' | cui heatmap --title Commits
```

`cui chart` compares, `cui line` shows how something changes, and `cui heatmap` makes a year out of
days and numbers.

The first column gives the names, also when they are numbers: `cui chart 2024=7 2025=9`.

## Code, JSON and changes

```sh
cui code src/Program.cs --lines 10-20 --mark 12
curl -s https://example.com/servers.json | cui json --hide password
git diff | cui diff --style SideBySide
cui markdown README.md
cui picture logo.png --height 12
```

## Ask

The question is drawn on the terminal, and only the answer goes to the output. So all of them work
inside `$(...)` and between pipes.

```sh
name=$(cui ask "Your name" --default Ann)
token=$(cui ask "Token" --password)
branch=$(git branch --format='%(refname:short)' | cui select --title "Branch")
git branch --format='%(refname:short)' | cui search --title "Delete" --many | xargs git branch -d
cui confirm "Delete everything?" --default no || exit
cd "$(cui folder ~/Projects)"
```

| Exit code | Meaning                                |
|-----------|----------------------------------------|
| 0         | an answer, or "yes"                    |
| 1         | "no"                                   |
| 2         | the command was written wrong          |
| 130       | cancelled with Esc or Ctrl+C           |

## Wait

```sh
cui spin "Loading packages" -- npm install
for file in *.png; do convert "$file" "${file%.png}.webp"; echo "$file"; done | cui progress "Pictures" --total 120
```

`cui spin` ends with the exit code of the command. When the output is not a terminal, for example in
a build on a server, there is no animation, only one line for the start and one for the end.

Both pass the output on to the next command of a pipe. When that one stops reading, as `head` does, they
stop too, with the exit code 141.

## Messages for scripts

```sh
cui ok "Deployed"
cui warn "The disk is almost full"
cui error "No connection"
cui note "Everything is <bold>up to date</>." --title "Status"
cui rule "Tests"
cui say "<bold>Done</> in <green>12 s</>"
cui banner Release --style Gradient
cui steps Build Test Deploy --current Test
git log -8 --format='%as=%s' | cui timeline --style Compact
cui qr https://example.com --caption "Scan me"
```

## PowerShell: objects in, objects out

```powershell
Get-Process | Sort-Object CPU -Descending | Select-Object -First 5 | Show-UITable Name, Id, CPU
Get-ChildItem -File | Show-UIChart Name Length -Title "Size"
Get-Process | Select-UI Name, Id -Title "Stop which one?" | Stop-Process
$name = Read-UI "Your name" -Default Ann
if (Confirm-UI "Deploy?") { Invoke-UI "Deploying" { ./deploy.ps1 } }
```

`Select-UI` gives back the same objects that went in, so the next command can work with them.

## Looks and themes

```sh
cui styles table
cui themes
cui table --style Neon --theme Dracula --file servers.csv
export CUI_THEME=Nord
```

Colors follow the terminal: none in a file or a pipe, and none with `NO_COLOR`.
`--color always` keeps them, for example for `less -R`.
