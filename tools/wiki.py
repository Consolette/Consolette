#!/usr/bin/env python3
"""Writes the migration guide into the wiki.

usage: python3 tools/wiki.py [--dry-run] [address of the wiki]

The guide is docs/MIGRATION.md, because there its examples are tried before every commit. The release copies it to the wiki, so
a change of that page in the wiki is lost. The first page of the wiki belongs to people: it is only written while it has
nothing but the sentence of GitHub. GitHub makes a wiki when somebody saves its first page in the browser.
"""
import os, re, subprocess, sys, tempfile

REPOSITORY = "https://github.com/Consolette/Consolette"
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
GUIDE, PAGE = "docs/MIGRATION.md", "Migration-guide"  # tools/release_notes.py links to this page
SITE = "https://consolette.github.io/Consolette/"
HOME = f"""Consolette makes console programs that are nice to look at, in C#.

- **[Migration guide]({PAGE})**: what to change in your program when a new version breaks something
- [What is new]({REPOSITORY}/releases) in every version
- [Guide]({REPOSITORY}/blob/main/docs/GUIDE.md) with examples for everything
- [Website]({SITE}) with a picture of every component
- [Ask or tell us something]({REPOSITORY}/issues)
"""


def guide():
    """The page for the wiki. It shows its name as the title, and links from a folder of the project do not work there."""
    with open(os.path.join(ROOT, GUIDE), encoding="utf-8") as file:
        text = re.sub(r"\A# .*\n+", "", file.read())

    def whole(link):
        path = os.path.normpath(os.path.join(os.path.dirname(GUIDE), link[1])).replace(os.sep, "/")
        return f"]({REPOSITORY}/blob/main/{path}{link[2] or ''})"

    text = re.sub(r"\]\((?!\w+:|#)([^)#]+)(#[^)]*)?\)", whole, text)
    return f"{text.rstrip()}\n\n---\n\nThe release writes this page from [{GUIDE}]({REPOSITORY}/blob/main/{GUIDE}). Something is missing? Change it there.\n"


def write(address, rehearsal):
    def git(*args):
        done = subprocess.run(["git", "-c", "user.name=github-actions[bot]", "-c", "user.email=41898282+github-actions[bot]@users.noreply.github.com", *args],
                              capture_output=True, text=True, encoding="utf-8", env={**os.environ, "GIT_TERMINAL_PROMPT": "0"})
        return done.returncode, re.sub(r"//[^/@\s]+@", "//", done.stdout + done.stderr).strip()  # a key in the address stays away from the log

    with tempfile.TemporaryDirectory(prefix="consolette-wiki-") as folder:
        code, said = git("clone", "--quiet", address, folder)
        home = os.path.join(folder, "Home.md")
        if code or not git("-C", folder, "rev-parse", "--verify", "HEAD")[1] or not os.listdir(folder)[1:]:
            raise SystemExit(f"wiki: there is no wiki yet, save its first page in the browser: {REPOSITORY}/wiki\n{said}")
        pages = {f"{PAGE}.md": guide()}
        if not os.path.exists(home) or re.fullmatch(r"Welcome to the \S+ wiki!\s*", open(home, encoding="utf-8").read()):
            pages["Home.md"] = HOME
        for name, text in pages.items():
            with open(os.path.join(folder, name), "w", encoding="utf-8", newline="\n") as file:
                file.write(text)
        git("-C", folder, "add", "-A")
        new = git("-C", folder, "diff", "--cached", "--quiet")[0] != 0
        if not new and not rehearsal:
            return print("wiki: the guide is there already")
        commit, push = ["commit", "--quiet", "-m", "Write the migration guide"], ["push", "--quiet", "origin", "HEAD"]
        for step in ([commit] if new else []) + [push + ["--dry-run"] if rehearsal else push]:  # a rehearsal always asks if it may write
            code, said = git("-C", folder, *step)
            if code:
                raise SystemExit(f"wiki: git {step[0]} did not work\n{said}")
        return print("wiki: a rehearsal writes nothing, but it could" if rehearsal else f"wiki: the guide is there, {REPOSITORY}/wiki/{PAGE}")


if __name__ == "__main__":
    args = [one for one in sys.argv[1:] if one != "--dry-run"]
    if len(args) > 1 or any(one.startswith("-") for one in args):
        raise SystemExit(__doc__)
    write(args[0] if args else f"{REPOSITORY}.wiki.git", len(args) < len(sys.argv) - 1)
