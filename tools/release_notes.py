#!/usr/bin/env python3
"""Writes what has changed since the last release, made from the commit messages (the rules stand in AGENTS.md).

  python3 tools/release_notes.py                 what the next release would say
  python3 tools/release_notes.py v0.2.0          what this release said
  python3 tools/release_notes.py --next          the next version: a feature makes 0.3.0 of 0.2.4, a repair makes 0.2.5
  python3 tools/release_notes.py --plan 0.3.0    why this version fits, or what is missing for it
  python3 tools/release_notes.py --release 0.3.0 writes the version and its changes into CHANGELOG.md and Directory.Build.props
  python3 tools/release_notes.py --check <file>  checks one commit message (used by .githooks/commit-msg)

Words of your own for the next release stand in CHANGELOG.md below "## Next". They come first in its notes.
What breaks programs needs a part "## From 0.2 to 0.3" in docs/MIGRATION.md. The release copies it to the
wiki (tools/wiki.py), and the notes link to that page.
"""
import datetime, os, re, subprocess, sys

REPOSITORY = "https://github.com/Consolette/Consolette"
SECTIONS = [("breaking", "💥 You have to change something"), ("feat", "⭐ New"), ("fix", "🐛 Fixed"), ("perf", "⚡ Faster and smaller"),
            ("docs", "📚 Documents"), ("revert", "⏪ Taken back")]
INSIDE = ("refactor", "test", "build", "ci", "style", "chore")
OPEN = ("breaking", "feat")  # everybody has to see these
LONG = 15  # another list with more lines is folded, a click opens it
TYPES = tuple(kind for kind, _ in SECTIONS[1:]) + INSIDE
TITLE = re.compile(r"(?P<type>[a-z]+)(\((?P<scope>[a-z0-9-]+)\))?(?P<breaking>!)?: (?P<text>\S.*)")
BREAKING = re.compile(r"^BREAKING[ -]CHANGE: (.+(?:\n(?!\n|[\w-]+: ).+)*)", re.M)
VERSION = re.compile(r"\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?")
GUIDE = "docs/MIGRATION.md"
WIDTH = 72


def git(*args):
    return subprocess.run(["git", *args], check=True, capture_output=True, text=True, encoding="utf-8").stdout


def tag_before(commit):
    """The last release that is part of this commit, None before the first one."""
    found = subprocess.run(["git", "describe", "--tags", "--match", "v[0-9]*", "--abbrev=0", commit], capture_output=True, text=True)
    return found.stdout.strip() if found.returncode == 0 else None


def commits(since, until):
    """(short hash, type, scope, text, what breaks or None), the newest first. A free title has the type None."""
    log = git("log", "--no-merges", "--format=%h%x1f%s%x1f%b%x1e", f"{since}..{until}" if since else until)
    for entry in filter(None, (e.strip("\n") for e in log.split("\x1e"))):
        short, title, body = entry.split("\x1f")
        match, says = TITLE.fullmatch(title), BREAKING.search(body)
        breaks = " ".join(says.group(1).split()) if says else ""
        if match and match["type"] in TYPES:
            yield short, match["type"], match["scope"], match["text"], breaks if says or match["breaking"] else None
        else:
            yield short, None, None, title, breaks if says else None


def text_of(path, commit):
    """A file as it is in this commit, empty when it has none."""
    found = subprocess.run(["git", "show", f"{commit}:{path}"], capture_output=True, text=True, encoding="utf-8")
    return found.stdout if found.returncode == 0 else ""


def changes_of(changelog, head):
    """What stands in the changelog below this head, "Next" or a version. None when it has no such head."""
    found = re.search(rf"^## {re.escape(head)}(?: – [^\n]*)?\n(.*?)(?=^## |\Z)", changelog, re.M | re.S)
    return found[1].strip() if found else None


def line_of(version):
    """Programs for 0.2.0 run with every 0.2, those for 2.0.0 with every 2."""
    major, minor = version.split(".")[:2]
    return major if major != "0" else f"0.{minor}"


def way_to(version, commit):
    """The head of the part of the guide that says how to come to this version, None when nobody has written it."""
    found = re.search(rf"^## (From \S+ to {re.escape(line_of(version))})$", text_of(GUIDE, commit), re.M)
    return found[1] if found else None


def part(kind, head, lines):
    """One list. The same parts of the project stand together, and there the newest line comes first."""
    text = "\n".join(line for _, line in sorted(lines, key=lambda one: one[0]))
    if kind not in OPEN and len(lines) > LONG:
        text = f"<details>\n<summary>Show all {len(lines)}</summary>\n\n{text}\n\n</details>"
    return f"### {head}\n\n{text}"


def notes(since, until, name):
    """The text of a release in Markdown. What the changelog says about a release that is out does not change any more."""
    version = name[1:] if VERSION.fullmatch(name[1:]) else None
    written = version and changes_of(text_of("CHANGELOG.md", until), version)
    if written:
        return written
    found, inside = {kind: [] for kind, _ in SECTIONS}, 0
    for short, kind, scope, text, breaks in commits(since, until):
        if since is None:
            breaks = None  # nobody has an older version, so nobody has to change something
        line = f"- {f'**{scope}**: ' if scope else ''}{text} ([{short}]({REPOSITORY}/commit/{short}))"
        if breaks is not None:
            found["breaking"].append((scope or "", line + (f"\n  {breaks}" if breaks else "")))
        if kind in found:
            found[kind].append((scope or "", line))
        elif breaks is None:
            inside += 1
    parts = [part(kind, head, found[kind]) for kind, head in SECTIONS if found[kind]]
    way = way_to(version or next_version(since, until), until) if found["breaking"] else None
    if way:
        address = f"{REPOSITORY}/wiki/Migration-guide#{re.sub('[^a-z0-9 -]', '', way.lower()).replace(' ', '-')}"
        parts[0] += f"\n\n**[{way}]({address})** shows every place with the old and the new code."
    if inside:
        parts.append(f"🔧 And {inside} {'change' if inside == 1 else 'changes'} inside of the project: tests, builds and tidying up.")
    own = changes_of(text_of("CHANGELOG.md", until), "Next")
    if own:
        parts.insert(0, own)
    if not parts:
        return "Nothing has changed."
    if since:
        parts.append(f"[All changes since {since}]({REPOSITORY}/compare/{since}...{name})")
    return "\n\n".join(parts)


def next_version(since, until):
    if since is None:
        return "0.1.0"
    major, minor, patch = (int(part) for part in since[1:].split("-")[0].split("."))
    all_of_them = list(commits(since, until))
    if any(breaks is not None for *_, breaks in all_of_them):
        return f"{major + 1}.0.0" if major else f"0.{minor + 1}.0"
    if any(kind == "feat" for _, kind, *_ in all_of_them):
        return f"{major}.{minor + 1}.0"
    return f"{major}.{minor}.{patch + 1}"


def count(number, one, many):
    return f"{number} {one if number == 1 else many}"


def plan(version):
    """Says why this version fits to what has changed, or stops with what is missing for it."""
    def stop(why):
        sys.exit(f"release_notes: {why}")

    def place(name):
        """Where a version stands in the row of all versions. A 1.0.0-beta comes before 1.0.0."""
        numbers, _, early = name.partition("-")
        return [*map(int, numbers.split(".")), not early]

    if not VERSION.fullmatch(version):
        stop(f'"{version}" is no version, write it like 1.2.3')
    if git("tag", "--list", f"v{version}").strip():
        stop(f"v{version} exists already")
    since, last = tag_before("HEAD"), None
    found, proposed = list(commits(since, "HEAD")), next_version(since, "HEAD")
    if not found:
        stop(f"nothing has changed since {since}")
    breaking = sum(breaks is not None for *_, breaks in found) if since else 0
    if since:
        last = since[1:]
        if place(version) < place(last):
            stop(f"{version} is older than {last}, the next one is {proposed}")
        if breaking and line_of(version) == line_of(last) and "-" not in last:
            stop(f"{count(breaking, 'change breaks', 'changes break')} programs, so it has to be {proposed} or more, not {version}")
        if breaking and not way_to(version, "HEAD"):
            stop(f'{count(breaking, "change breaks", "changes break")} programs, and {GUIDE} has no part "## From {line_of(last)} to {line_of(version)}" that says what to do')
    kinds = [kind for _, kind, *_ in found]
    what = [count(breaking, "change breaks", "changes break") + " programs"] if breaking else []
    what += [count(kinds.count("feat"), "is", "are") + " new"] if "feat" in kinds else []
    what += [count(kinds.count("fix"), "repairs", "repair") + " something"] if "fix" in kinds else []
    what = (", ".join(what[:-1]) + " and " + what[-1] if len(what) > 1 else what[0]) if what else "only small things have changed"
    print(f"Version {version}, {f'after {last}' if last else 'the first one'}: {what}." + (f" The rules in AGENTS.md give {proposed}." if version != proposed else ""))


def release(version):
    """Writes both files. The commit and the tag are the work of tools/release.sh."""
    if not VERSION.fullmatch(version):
        sys.exit(f"release_notes: \"{version}\" is no version, write it like 1.2.3")
    root = git("rev-parse", "--show-toplevel").strip()
    changelog, project = os.path.join(root, "CHANGELOG.md"), os.path.join(root, "Directory.Build.props")
    before = open(changelog, encoding="utf-8").read()
    if f"\n## {version} " in before:
        sys.exit(f"release_notes: CHANGELOG.md has {version} already")
    before = re.sub(r"^## Next\n.*?(?=^## |\Z)", "", before, flags=re.M | re.S)  # the notes have these words
    head, _, older = before.partition("\n## ")
    entry = f"## {version} – {datetime.date.today().isoformat()}\n\n{notes(tag_before('HEAD'), 'HEAD', 'v' + version)}\n"
    with open(changelog, "w", encoding="utf-8", newline="\n") as file:
        file.write(head.rstrip("\n") + "\n\n" + entry + (f"\n## {older}" if older else ""))
    text, count = re.subn(r"<Version>[^<]*</Version>", f"<Version>{version}</Version>", open(project, encoding="utf-8").read())
    if count != 1:
        sys.exit("release_notes: Directory.Build.props needs exactly one <Version>")
    with open(project, "w", encoding="utf-8", newline="\n") as file:
        file.write(text)


def problems(message):
    """What is wrong with a commit message, in words."""
    lines = [line.rstrip() for line in message.split("\n") if not line.startswith("#")]
    while lines and not lines[-1]:
        lines.pop()
    if not lines or not lines[0]:
        return ["the title is missing"]
    title, body, found = lines[0], lines[1:], []
    if re.match(r"(Merge|Revert|fixup!|squash!) ?", title):
        return []
    match = TITLE.fullmatch(title)
    if not match:
        return [f'the title has to look like "feat(table): group rows and show totals", not "{title}"']
    if match["type"] not in TYPES:
        found.append(f'"{match["type"]}" is no type, take one of: {", ".join(TYPES)}')
    if len(title) > WIDTH:
        found.append(f"the title has {len(title)} characters, {WIDTH} is the most")
    if title.endswith("."):
        found.append("the title ends without a period")
    if re.match(r"[A-Z][a-z]", match["text"]):
        found.append("the title goes on with a small letter after the colon")
    if body and body[0]:
        found.append("an empty line has to stand below the title")
    if not any(line.startswith("- ") for line in body):
        found.append('below the title a list says what was done, every line begins with "- "')
    found += [f"this line has more than {WIDTH} characters: {line}" for line in body if len(line) > WIDTH and " " in line.strip("- ") and "://" not in line]
    if match["breaking"] and not BREAKING.search("\n".join(body)):
        found.append('a title with "!" needs a line "BREAKING CHANGE: what to write instead"')
    return found


def main(args):
    if args[:1] == ["--check"] and len(args) == 2:
        found = problems(open(args[1], encoding="utf-8").read())
        if found:
            sys.exit("commit-msg: commit REFUSED, the rules stand in AGENTS.md\n" + "\n".join(f"  - {what}" for what in found))
    elif args == ["--next"]:
        print(next_version(tag_before("HEAD"), "HEAD"))
    elif args[:1] == ["--plan"] and len(args) == 2:
        plan(args[1])
    elif args[:1] == ["--release"] and len(args) == 2:
        release(args[1])
    elif not args:
        print(notes(tag_before("HEAD"), "HEAD", "HEAD"))
    elif len(args) == 1 and not args[0].startswith("-"):
        print(notes(tag_before(args[0] + "^"), args[0], args[0]))
    else:
        sys.exit(__doc__)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main(sys.argv[1:])
