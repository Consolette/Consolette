# In your shell

`cui` brings the components of Consolette to zsh, bash, fish and PowerShell. It is one small program
without anything else to install, and it starts in a few milliseconds.

```sh
docker ps | cui show
df -h | cui table --style Rounded
git ls-files | cui tree --style Folders
cui chart api=41 worker=12 db=77 --style Gradient
name=$(cui ask "Your name")
cui confirm "Deploy to production?" && ./deploy.sh
ui_run "Build" make all
cui examples
```

`cui examples` shows a list with a picture of everything. Enter prints the line for it and copies it.

## Install

With Homebrew on macOS and Linux, from version 0.2 on:

```sh
brew install consolette/tap/cui
```

macOS and Linux:

```sh
curl -fsSL https://github.com/Consolette/Consolette/releases/latest/download/install.sh | sh
```

Windows:

```powershell
irm https://github.com/Consolette/Consolette/releases/latest/download/install.ps1 | iex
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

In zsh the line goes below `compinit`. With `--keys`, Ctrl+R finds an old command, Alt+C goes to
a folder, and Alt+T runs a line and shows its output as a table: `eval "$(cui init zsh --keys)"`.

With `--show` that happens by itself for the commands that you name. The next part says how.

## Tables without another word

`cui show` finds out what it gets. Columns, CSV and lists in JSON become a table, other JSON and patches
get colors, and every other text stays as it is.

```sh
docker ps | cui show
curl -s https://example.com/servers.json | cui show
git diff | cui show
cui show README.md
```

Name your commands once, in the settings of your shell, and you never write it again:

```sh
eval "$(cui init zsh --keys --show df,ps,'docker ps','kubectl get')"
```

```text
$ kubectl get pods
NAME                  READY  STATUS            RESTARTS     AGE
────────────────────────────────────────────────────────────────
web-5d8f7c9b6d-2xkqv  1/1    Running           0            3d4h
mail-7c6b5d4f9-8hjzp  0/1    CrashLoopBackOff  12 (2m ago)  41m
```

| You write                      | You get                                                                    |
|--------------------------------|----------------------------------------------------------------------------|
| `df -h`                        | a table, because `df` is in the list                                       |
| `docker ps -a`                 | a table too, and `docker run` and all the others work as before            |
| `df -h \| grep disk > a.txt`   | the same as always: in a pipe, in `$(...)` and in a file nothing changes   |
| `cat servers.json` and Alt+T   | Alt+T is Enter with `\| cui show` at the end, for any command              |

The exit code stays the one of the command. Alt+T writes a pipe on the line, and in PowerShell Enter does it too, so there it is the one of `cui show`, as with every pipe.
A program that runs for a long time, such as `ping`, shows every line when it comes.

- Name commands that print rows and end. `vim`, `top` and `less` need the terminal for themselves.
- Put the line at the end of the file, below everything that changes `PATH`: only programs that are there get a function.
  It also belongs below `bindkey -v`, `set -o vi` or `Set-PSReadLineOption -EditMode Vi`, which would take its keys away again.
- The words stand right behind the program: `kubectl get` is for `kubectl get pods`, and not for `kubectl -n web get pods`.
- `command df` runs the program alone. An alias such as `alias df='df -h'` still works. In fish an alias is a function too, and the later one counts.
- When the window is too narrow for a table, the text stays as it is.
- On a Mac press Esc and then T, or switch on that the Option key works as Alt or Meta in the settings of your terminal.
  fish waits only a moment for the T: `set -g fish_escape_delay_ms 500` gives you half a second.

`cui show` draws only what it knows for sure: the first line has to look like names of columns. For everything else
take `cui table`, which believes what you say. With `--width 80` or `--color always` it draws in a pipe and in a file too.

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
cui table --file hosts.csv --group region
du -sk * | cui chart --columns 2,1 --title "Size of folders"
```

`name:Title` gives a column another title, `--sort -name` starts with the largest. `--group region` puts the rows of
every region together, with its name above them.

An empty list is no mistake: `cui table` shows the names of `--columns`, or `(no data)`, with the exit code 0.
When a line of a CSV has too many or too few values, the table is there and the error stream says which line it is.

## Charts and days

```sh
cui line 3 7 4 9 12 8 --title Requests
cui line --file load.csv --columns time,cpu,memory
cui gauge CPU=41 Memory=78 --style Arc
cui calendar 2026-12 --mark 2026-12-24=Party
git log --format=%as | sort | uniq -c | awk '{print $2","$1}' | cui heatmap --title Commits
cui histogram --file times.csv --columns ms --unit ms --middle
cui flowchart "Build -> Test -> Deploy" "Test -> Repair: failed"
```

`cui chart` compares, `cui line` shows how something changes, `cui heatmap` makes a year out of
days and numbers, and `cui histogram` shows how often numbers come. `cui flowchart` reads Mermaid too.

The first column gives the names, also when they are numbers: `cui chart 2024=7 2025=9`.

## Files and long texts

```sh
cui code src/Program.cs --lines 10-20 --mark 12
curl -s https://example.com/servers.json | cui json --hide password
curl -s https://example.com/servers.json | cui json --browse
git ls-files | cui tree --browse
git diff | cui diff --style SideBySide
cui markdown README.md
cui picture logo.png --height 12
cui picture logo.png --on white
cui picture boat.gif
cui hex logo.png --rows 8 --find PNG
git log --color=always | cui pager
cui pager app.log --follow
tail -f app.log | cui highlight --word timeout=error --word api=teal
```

`--browse` opens JSON or a tree on the whole window: `→` opens a level, `←` closes it, `+` and `-` do it with all, `q` ends it.
Into a pipe or a file everything is written as without it.

`cui pager` has search with `/` and keeps the colors of other programs. With `--follow` it stays at the
end while the text grows. Scroll up, and it waits. End goes on.

`cui markdown` shows an answer that comes in pieces while it comes.

## Ask

The question is drawn on the terminal, and only the answer goes to the output. So all of them work
inside `$(...)` and between pipes.

```sh
name=$(cui ask "Your name" --default Ann)
token=$(cui ask "Token" --password)
version=$(cui ask "Version" --match '^[0-9]+\.[0-9]+$' --hint "Write it like 1.2")
cui write "What did you change?" | git commit -F -
cui confirm "Delete everything?" --default no || exit
cui confirm "Delete the server?" --type web-1 || exit
answer=$(cui dialog "Save the changes?" "2 files are not saved." -b Save -b Discard -b Cancel)
```

| Exit code | Meaning                                                                                |
|-----------|----------------------------------------------------------------------------------------|
| 0         | an answer, or "yes"                                                                    |
| 1         | "no", or nobody could answer: there is no terminal, no line in the pipe and no default |
| 2         | the command was written wrong                                                          |
| 130       | cancelled with Esc or Ctrl+C                                                           |

`--match` takes a regular expression and asks again until the answer fits it. In a form it is for one field:
`cui form Release version --match version='^[0-9]+$' --hint version="Only digits"`.

Without a terminal, for example in a test, the answers come from a file or a pipe: `./deploy.sh < answers.txt`.
Every question takes one line, as `read` does, and leaves the rest for the next one.

### Choose from a list, a table or files

```sh
branch=$(git branch --format='%(refname:short)' | cui select --title "Branch")
git branch --format='%(refname:short)' | cui search --title "Delete" --many | xargs git branch -d
tag=$(git tag | cui search --title "Tag" --new)
cui order Speed Looks Price --title "Most important first"
ps aux | cui pick --columns PID,%CPU,COMMAND --take PID --title "Stop which one?" | xargs kill
cui browse --file servers.csv
nano "$(cui file ~/Projects --only '*.md')"
cd "$(cui folder ~/Projects)"
```

Every list filters while you type. An item can have more than a text: `--columns` is what is shown,
`--take` is what is printed, `--group` is a title above the items, and `--hint` stands behind them.

```sh
cui select --file hosts.csv --columns name --take address --group region --hint state
```

`cui pick` prints the row with a tab between the cells, one column with `--take`, or JSON with `--json`.

### Days, numbers, switches

```sh
day=$(cui date "Delivery" --min today --max +30)
start=$(cui date "Start" --time=08:00)
set -- $(cui dates "Holiday" --most 14)
at=$(cui time "Backup at" --default 22:00 --step 15)
accent=$(cui color "Accent" --default teal)
volume=$(cui slide Volume --default 40 --step 5 --unit %)
cui toggle Settings dark=on sounds backup=on
stars=$(cui rate "How was it?")
```

A day is printed as `2026-12-24`, a time as `08:30` and a color as `#ff8800`.

### Many things on one screen

```sh
answers=$(cui form "New project" name port:number=8080 env=dev,staging docker=on) || exit
eval "$answers"
echo "$name listens on $port"
```

A field is one word: `name:kind=value`. Without a kind it is a text, with several values a list, and with
`on` or `off` a switch. The kinds are `text`, `password`, `number`, `toggle`, `list`, `many`, `date`,
`time`, `color`, `slide`, `rate` and `long`.

`cui form` prints lines like `name='My shop'`. They are safe for `eval`, whatever somebody types.
`--json` is for another program, and fish has its own lines: `cui form "New project" name --fish | source`.

## Wait

```sh
cui spin "Loading packages" -- npm install
cui spin "Building" --lines -- make all
for file in *.png; do convert "$file" "${file%.png}.webp"; echo "$file"; done | cui progress "Pictures" --total 120
ls *.png | cui together "Shrinking" -- convert {} -resize 50% small/{}
cui countdown 10s "The server starts again" && ./restart.sh
```

`--style` takes another spinner of the library, and `--icons` your own signs, emoji or words. They change by
themselves at a speed that fits, or with `--interval` in milliseconds.

```sh
cui spin "Deploying" --icons 🌑,🌓,🌕,🌗 -- ./deploy.sh
cui spin "the report" --icons Reading,Checking,Saving -- ./report.sh
```

`--lines` shows the last lines of the command below the spinner. `cui together` runs the command for many
items at the same time. Items that fail stay red, and the others go on.

`cui spin` and `ui_run` end with the exit code of the command, also in a script with `set -e` or `pipefail`
and when a function ends with `exit`. In bash and zsh Ctrl+C ends the command and the whole script; in fish
and PowerShell this is not tested yet. When the output is not a terminal, for example in a build on a
server, there is no animation, only one line for the start and one for the end.

`cui countdown` waits and shows how much time is left, for example `90s`, `5m` or `1h30m`. As on a kitchen timer `1:30` is a
minute and a half, and `1:30:00` has hours. At the end nothing stays on the screen, and Ctrl+C ends the script too.
`--style Digits` can be read from far away. How long a command takes stands behind its name after `cui spin`.

Keys that somebody presses meanwhile are not shown. A command that reads from the terminal still gets its lines.

Both pass the output on to the next command of a pipe. When that one stops reading, as `head` does, they
stop too, with the exit code 141.

## Messages for scripts

```sh
cui ok "Deployed"
cui warn "The disk is almost full"
cui error "No connection"
cui note "Everything is up to date." --title "Status"
cui rule "Tests"
cui say "<bold>Done</> in <green>12 s</>"
cui banner Release --style Gradient
cui banner "Ship it" --style Slant --move light   # a light runs over it, then it stays
cui banner "My tool" --list                       # your text in every look
cui steps Build Test Deploy --current Test
git log -8 --format='%as=%s' | cui timeline --style Compact
cui qr https://example.com --caption "Scan me"
cui chips Travel Food Music --chosen Food
cui log "Server started" port=5000 --category web
cui log "The disk is almost full" --kind warning
make 2>&1 | cui log --category build --style Short
```

The words are shown as they are, so a path such as `C:\new` stays a path. For a new line write a real one:
`$'one\ntwo'` in zsh and bash, `one\ntwo` without quotes in fish, `` "one`ntwo" `` in PowerShell.

Only `cui say` and `cui guide say` read tags such as `<bold>`; a real `<` is written `\<` there: `cui say 'List\<b>'`.

The kinds of `cui log` are `debug`, `info`, `success`, `warning` and `error`, and `--level` is another name for `--kind`.

`cui guide` puts the lines of a script on one line, from the start to the end:

```sh
cui guide start "New project"
cui guide part "Files"
cui guide ok "12 files"
cui guide warn "No tests yet"
cui guide end "Ready"
```

## The terminal

```sh
git rev-parse HEAD | cui copy
make; cui notify "The build is done"                # only when you look at another window
[ "$(cui terminal background)" = light ] && export CUI_THEME=Paper
```

`cui copy` works through ssh too. `cui terminal` shows everything that the terminal can do.

## Three small scripts

Deploy, with a question that nobody answers by accident:

```sh
#!/bin/sh
# deploy
cui guide start "Deploy"
env=$(cui select staging production --title "Where to?") || { cui guide end "Nothing has changed"; exit 1; }
if [ "$env" = production ]; then
  cui confirm "Change the real page?" --type production || { cui guide end "Nothing has changed"; exit 1; }
fi
cui spin "Tests" -- ./test.sh || exit 1
cui spin "Upload to $env" --lines -- ./upload.sh "$env" || exit 1
cui guide end "Deployed to $env"
```

Choose a git branch. The newest is the first one, and a new name makes a new branch:

```sh
#!/bin/sh
# branch
branch=$(git for-each-ref refs/heads --sort=-committerdate --format='%(refname:short)%09%(committerdate:relative)' |
  cui search --title "Branch" --from tsv --no-header --columns 1 --hint 2 --new) || exit
git switch --quiet "$branch" 2>/dev/null || git switch --quiet --create "$branch" || exit
cui ok "You are on $branch"
```

Make a project:

```sh
#!/bin/sh
# project
answers=$(cui form "New project" name kind=web,api,tool port:number=8080 git=on --required name) || exit
eval "$answers"
mkdir "$name" || exit
cui guide start "$name"
printf '# %s\n\nA %s on port %s.\n' "$name" "$kind" "$port" > "$name/README.md"
cui guide ok "README.md"
[ "$git" = true ] && git init --quiet "$name" && cui guide ok "git"
cui guide end "cd $name"
```

## PowerShell: objects in, objects out

```powershell
Get-Service | Show-UI
Get-Process | Sort-Object CPU -Descending | Select-Object -First 5 | Show-UITable Name, Id, CPU
Import-Csv hosts.csv | Show-UITable Name, Load -GroupBy Region -Total
Get-ChildItem -File | Show-UIChart Name Length -Title "Size"
Get-Process | Select-UI Name, Id -Title "Stop which one?" | Stop-Process
$name = Read-UI "Your name" -Default Ann
if (Confirm-UI "Deploy?") { Invoke-UI "Deploying" { ./deploy.ps1 } }
$project = cui form "New project" name port:number=8080 --json | ConvertFrom-Json
```

`Select-UI` gives back the same objects that went in, so the next command can work with them.

`Show-UI` finds out what it gets:

| What comes                                        | What you see                                                              |
|---------------------------------------------------|---------------------------------------------------------------------------|
| files, processes, services and other objects      | a table with the columns that PowerShell shows, files under their folder  |
| rows of `Import-Csv` or `ConvertFrom-Json`        | a table with all their columns                                            |
| one object with many facts, or a hash table       | a list of names and values                                                |
| days, numbers, the rows of `Format-Table`         | the same as without it                                                    |
| text                                              | the same as from `cui show`                                               |

`--show` works here too, for programs and for cmdlets. The list is one text in quotes:

```powershell
cui init powershell --keys --show 'docker ps,kubectl get,Get-Service' | Out-String | Invoke-Expression
```

Enter writes `| cui show` behind these commands, or `| Show-UI` behind a cmdlet, so you see it on the line. Alt+T does it for any line.

Windows PowerShell 5.1 reads the output of programs in an old encoding. This line in `$PROFILE` repairs signs such as `…` and `é`:

```powershell
$OutputEncoding = [Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
```

## Looks and themes

```sh
cui styles table
cui themes
cui table --style Neon --theme Dracula --file servers.csv
export CUI_THEME=Nord
```

Colors follow the terminal: none in a file or a pipe, and none with `NO_COLOR`.
`--color always` keeps them, for example for `less -R`.

`--plain` uses words and no drawings, for a screen reader: `cui --plain select dev staging`.
