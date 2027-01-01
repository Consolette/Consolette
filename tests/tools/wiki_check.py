#!/usr/bin/env python3
"""Tries the script that writes the migration guide into the wiki.

usage: python3 tests/tools/wiki_check.py

The wiki is a folder on this computer here.
"""
import os, re, shutil, subprocess, sys, tempfile

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
WORK = tempfile.mkdtemp(prefix="consolette-wiki-check-")
ENV = {**{name: value for name, value in os.environ.items() if not name.startswith("GIT_")}, "GIT_CONFIG_GLOBAL": os.devnull, "GIT_CONFIG_NOSYSTEM": "1"}
failures, count = [], 0


def check(name, good, more=""):
    global count
    count += 1
    if not good:
        failures.append(name)
        print(f"[FAIL] {name}\n{more}")


def run(*command):
    done = subprocess.run(command, capture_output=True, text=True, encoding="utf-8", env=ENV, stdin=subprocess.DEVNULL)
    return done.returncode, done.stdout + done.stderr


def read(*path):
    with open(os.path.join(ROOT, *path), encoding="utf-8") as file:
        return file.read()


def wiki(name, **pages):
    """A wiki with these pages, as GitHub makes one. GitHub calls its branch master."""
    address, folder = os.path.join(WORK, name + ".git"), os.path.join(WORK, name)
    run("git", "init", "--quiet", "--bare", "-b", "master", address)
    if pages:
        run("git", "clone", "--quiet", address, folder)
        for page, text in pages.items():
            with open(os.path.join(folder, page + ".md"), "w", encoding="utf-8") as file:
                file.write(text)
        run("git", "-C", folder, "add", "-A")
        run("git", "-C", folder, "-c", "user.name=Ann", "-c", "user.email=ann@example.com", "commit", "--quiet", "-m", "Initial Home page")
        run("git", "-C", folder, "push", "--quiet", "origin", "HEAD:master")
    return address


def write(*arguments):
    return run(sys.executable, os.path.join(ROOT, "tools", "wiki.py"), *arguments)


def page(address, name):
    return run("git", "-C", address, "show", f"master:{name}.md")[1]


def commits(address):
    return run("git", "-C", address, "rev-list", "--count", "master")[1].strip()


one = wiki("one", Home="Welcome to the Consolette wiki!\n")
code, said = write("--dry-run", one)
check("a rehearsal writes nothing", code == 0 and "writes nothing" in said and commits(one) == "1", said)
code, said = write(one)
check("the guide is written", code == 0 and "the guide is there, https://github.com/Consolette/Consolette/wiki/Migration-guide" in said, said)
guide, source = page(one, "Migration-guide"), read("docs", "MIGRATION.md")
check("every part of the guide is there", re.findall("^##+ .+$", guide, re.M) == re.findall("^##+ .+$", source, re.M) != [], guide)
check("the code too, letter by letter", re.findall(r"```.*?```", guide, re.S) == re.findall(r"```.*?```", source, re.S) != [], guide)
check("the title is the name of the page, not a second one", not re.search("^# ", re.sub(r"```.*?```", "", guide, flags=re.S), re.M) and guide.startswith("What you have to change"), guide)
links = re.findall(r"\]\(([^)]+)\)", guide)
check("every link is a whole address", len(links) > 2 and all(link.startswith(("https://", "#")) for link in links), str(links))
files = [link.split("/blob/main/")[1].split("#")[0] for link in links if "/blob/main/" in link]
check("the files of the project that it links are there", "CHANGELOG.md" in files and all(os.path.exists(os.path.join(ROOT, file)) for file in files), str(files))
check("it says where to change it", "The release writes this page from [docs/MIGRATION.md]" in guide, guide)
home = page(one, "Home")
check("the first page leads to it", "(Migration-guide)" in home and "Welcome to the" not in home, home)
check("the files of the project that it links are there too", all(os.path.exists(os.path.join(ROOT, file)) for file in re.findall(r"/blob/main/([^)#]+)", home)), home)
code, said = write(one)
check("a second time there is nothing to do", code == 0 and "there already" in said and commits(one) == "2", said)
code, said = write("--dry-run", one)
check("a rehearsal has nothing to do either", code == 0 and "it could" in said and commits(one) == "2", said)
with open(os.path.join(WORK, "reads"), "w", encoding="utf-8") as file:  # everybody may read this wiki, and nobody may write into it
    file.write(f'[url "{WORK}/nobody"]\n    pushInsteadOf = {one}\n')
ENV["GIT_CONFIG_GLOBAL"] = file.name
code, said = write("--dry-run", one)
check("but it finds out that the key may not write", code == 1 and "git push did not work" in said, said)
ENV["GIT_CONFIG_GLOBAL"] = os.devnull
two = wiki("two", Home="Our own words.\n", Ideas="A list\n", **{"Migration-guide": "old\n"})
code, said = write(two)
check("the pages of people stay as they are", code == 0 and page(two, "Home") == "Our own words.\n" and page(two, "Ideas") == "A list\n" and page(two, "Migration-guide") == guide, said)
for name, address in (("a wiki without a page", wiki("three")), ("no wiki", os.path.join(WORK, "nothing.git"))):
    code, said = write(address)
    check(f"{name}: it says what to do", code == 1 and "save its first page in the browser" in said, said)
code, said = write("http://ann:secret@127.0.0.1:1/wiki.git")
check("a key in the address is not shown", code == 1 and "secret" not in said, said)
check("a wrong word explains how it is used", write("--force")[0] == 1 and "usage: python3 tools/wiki.py" in write("--force")[1])

release = read(".github", "workflows", "release.yml")
check("the guide is there before the release that links to it", re.search(r"^  publish:\n    needs: \[.*\bwiki\b.*\]$", release, re.M), release)

shutil.rmtree(WORK)
print(f"wiki_check: {count} checks, {len(failures)} FAILED")
sys.exit(1 if failures else 0)
