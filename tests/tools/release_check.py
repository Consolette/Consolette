#!/usr/bin/env python3
"""Tries tools/release_notes.py, tools/release.sh and the hook for commit messages in small repositories of their own.

usage: python3 tests/tools/release_check.py

Nothing leaves this computer: "GitHub" is a folder, and tools/ship.sh is replaced by a plain push.
"""
import glob, os, re, shutil, signal, subprocess, sys, tempfile, time

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
WORK = os.path.realpath(tempfile.mkdtemp(prefix="consolette-release-"))
ENV = {**{k: v for k, v in os.environ.items() if not k.startswith("GIT_")}, "GIT_CONFIG_GLOBAL": os.devnull, "GIT_CONFIG_NOSYSTEM": "1",
       "GIT_AUTHOR_NAME": "Test", "GIT_AUTHOR_EMAIL": "test@example.com", "GIT_COMMITTER_NAME": "Test", "GIT_COMMITTER_EMAIL": "test@example.com"}
# "gh" is a small program here that knows the user of nuget.org only when the file USER says it.
os.makedirs(os.path.join(WORK, "bin"))
USER = os.path.join(WORK, "nuget-user")
with open(os.path.join(WORK, "bin", "gh"), "w") as gh:
    gh.write(f'#!/bin/sh\n[ "$*" = "variable get NUGET_USER" ] && cat "{USER}"\n')
os.chmod(os.path.join(WORK, "bin", "gh"), 0o755)
ENV["PATH"] = os.path.join(WORK, "bin") + os.pathsep + ENV["PATH"]
failures, count = [], 0


def check(name, good, more=""):
    global count
    count += 1
    if not good:
        failures.append(name)
        print(f"[FAIL] {name}\n{more}")


def run(folder, *command, keys=""):
    done = subprocess.run(command, cwd=folder, env=ENV, input=keys, capture_output=True, text=True, encoding="utf-8")
    return done.returncode, done.stdout + done.stderr


def repository(name):
    """A copy of the tools with a remote beside it."""
    folder, remote = os.path.join(WORK, name), os.path.join(WORK, name + ".git")
    os.makedirs(os.path.join(folder, "tools"))
    os.makedirs(os.path.join(folder, ".githooks"))
    for file in ("tools/release_notes.py", "tools/release.sh", ".githooks/commit-msg", "Directory.Build.props"):
        shutil.copy(os.path.join(ROOT, file), os.path.join(folder, file))
    with open(os.path.join(folder, "CHANGELOG.md"), "w", encoding="utf-8") as file:
        file.write("# Changelog\n\nThe newest version first.\n")
    with open(os.path.join(folder, "tools", "ship.sh"), "w") as file:
        file.write("#!/bin/sh\nexec git push --quiet origin HEAD:main\n")
    os.chmod(os.path.join(folder, "tools", "ship.sh"), 0o755)
    run(WORK, "git", "init", "--quiet", "--bare", "-b", "main", remote)
    run(folder, "git", "init", "--quiet", "-b", "main")
    run(folder, "git", "config", "core.hooksPath", ".githooks")
    run(folder, "git", "remote", "add", "origin", remote)
    run(folder, "git", "add", "-A")
    code, said = run(folder, "git", "commit", "--quiet", "-m", "build: set up the project\n\n- add the tools")
    check(f"{name}: the first commit", code == 0, said)
    return folder


def commit(folder, message):
    code, said = run(folder, "git", "commit", "--quiet", "--allow-empty", "-m", message)
    check(f'commit "{message.splitlines()[0]}"', code == 0, said)


def notes(folder, *args):
    code, said = run(folder, sys.executable, "tools/release_notes.py", *args)
    check(f"release_notes {' '.join(args)} ends well", code == 0, said)
    return re.sub(r"\(\[[0-9a-f]{7,}\]\(https://github\.com/Consolette/Consolette/commit/[0-9a-f]{7,}\)\)", "(link)", said).strip()


def test_ship():
    """Only the commit that GitHub has tested goes to main, also when somebody commits while it works."""
    folder = repository("ship")
    shutil.copy(os.path.join(ROOT, "tools", "ship.sh"), os.path.join(folder, "tools", "ship.sh"))
    commit(folder, "feat: say hello\n\n- add a text")
    begun, answer = os.path.join(WORK, "ship-begun"), os.path.join(WORK, "ship-answer")
    with open(os.path.join(folder, "tools", "ci_green.sh"), "w") as file:
        # Not finished at the first look. In this time a new commit is made.
        file.write(f'#!/bin/sh\n[ -e "{begun}" ] && exit "$(cat "{answer}")"\ntouch "{begun}"\n'
                   'git commit --quiet --allow-empty -m "docs: explain more\n\n- add a page" >/dev/null 2>&1\nexit 2\n')
    os.chmod(os.path.join(folder, "tools", "ci_green.sh"), 0o755)
    place = lambda name: run(folder, "git", "rev-parse", name)[1].strip()
    ENV["SHIP_WAIT"] = "0"
    for result, name in ((1, "red"), (0, "green")):
        if os.path.exists(begun):
            os.remove(begun)
        with open(answer, "w") as file:
            file.write(str(result))
        tested, before = place("HEAD"), run(folder, "git", "ls-remote", "origin", "refs/heads/main")[1]
        code, said = run(folder, "sh", "tools/ship.sh")
        after = run(folder, "git", "ls-remote", "origin", "refs/heads/main")[1]
        check(f"ship: a commit was made while GitHub worked ({name})", place("HEAD") != tested, said)
        if result:
            check("ship: red leaves main as it was", code == 1 and after == before, said + after)
        else:
            check("ship: green sends the tested commit and not the new one", code == 0 and after.startswith(tested), said + after)
    del ENV["SHIP_WAIT"]


def test_notes():
    folder = repository("notes")
    commit(folder, "feat(table): group rows\n\n- add GroupBy")
    commit(folder, "fix: keep the cursor visible\n\n- show it after an error")
    commit(folder, "test: cover the table\n\n- add tests")
    commit(folder, "refactor(table)!: rename a method\n\n- use one name\n\nBREAKING CHANGE: Look is Style now")
    check("the first version", notes(folder, "--next") == "0.1.0")
    first = notes(folder)
    check("before the first release nothing can break", "💥" not in first and "Look is Style" not in first, first)
    check("the first notes", first == "### ⭐ New\n\n- **table**: group rows (link)\n\n### 🐛 Fixed\n\n- keep the cursor visible (link)\n\n"
          "🔧 And 3 changes inside of the project: tests, builds and tidying up.", first)
    run(folder, "git", "tag", "v0.1.0")
    check("nothing new", notes(folder) == "Nothing has changed.", notes(folder))
    commit(folder, "perf(text): break lines faster\n\n- measure once")
    check("a repair or more speed is a small step", notes(folder, "--next") == "0.1.1")
    commit(folder, "docs: explain the colors\n\n- add a page")
    commit(folder, "feat(chart): add a map\n\n- add Heatmap")
    check("a feature is a bigger one", notes(folder, "--next") == "0.2.0")
    commit(folder, "refactor(input)!: rename a method\n\n- use one name\n\nBREAKING CHANGE: Look is Style now, in every\ncomponent.\n\nCloses #7")
    check("before 1.0 a break is like a feature", notes(folder, "--next") == "0.2.0")
    second = notes(folder)
    check("the order of the parts", re.findall("^### (.+)$", second, re.M) == ["💥 You have to change something", "⭐ New", "⚡ Faster and smaller", "📚 Documents"], second)
    check("what has to change stands there", "- **input**: rename a method (link)\n  Look is Style now, in every component.\n" in second, second)
    check("a break is not counted a second time", "🔧" not in second, second)
    check("a link to everything", second.endswith("[All changes since v0.1.0](https://github.com/Consolette/Consolette/compare/v0.1.0...HEAD)"), second)
    run(folder, "git", "tag", "v1.4.2")
    released = notes(folder, "v1.4.2")
    check("the notes of a tag", released == second.replace("...HEAD", "...v1.4.2"), released)
    check("the notes of the first tag", notes(folder, "v0.1.0") == first)
    commit(folder, "fix(cli)!: end with 2\n\n- change the code\n\nBREAKING CHANGE: a wrong option ends with 2")
    check("after 1.0 a break makes a big step", notes(folder, "--next") == "2.0.0")
    run(folder, "git", "tag", "v2.0.0")
    for number in range(16):
        commit(folder, f"feat({'table' if number % 2 else 'chart'}): add part {number}\n\n- add it")
    for number in range(15):
        commit(folder, f"fix(input): repair part {number}\n\n- repair it")
    shown = notes(folder)
    check("what is new is always in sight, one part of the project after the other, the newest first", shown.startswith("### ⭐ New\n\n- **chart**: add part 14 (link)\n- **chart**: add part 12 (link)\n")
          and "- **chart**: add part 0 (link)\n- **table**: add part 15 (link)\n" in shown, shown)
    check("a short list is open", "### 🐛 Fixed\n\n- **input**: repair part 14 (link)\n" in shown and "<details>" not in shown, shown)
    commit(folder, "fix: repair one more\n\n- repair it")
    shown = notes(folder)
    check("a long list of repairs is folded", "### 🐛 Fixed\n\n<details>\n<summary>Show all 16</summary>\n\n- repair one more (link)\n- **input**: repair part 14 (link)\n" in shown
          and "- **input**: repair part 0 (link)\n\n</details>\n\n[All changes" in shown and shown.count("<details>") == 1, shown)


def write(folder, path, text, message):
    """Changes a file of the project, in a commit of its own."""
    os.makedirs(os.path.dirname(os.path.join(folder, path)) or folder, exist_ok=True)
    with open(os.path.join(folder, path), "w", encoding="utf-8") as file:
        file.write(text)
    run(folder, "git", "add", path)
    commit(folder, message)


def test_plan():
    """Before a release it says which version fits, and why. What breaks programs needs a part in the guide."""
    folder = repository("plan")

    def plan(version, *words, good=True):
        code, said = run(folder, sys.executable, "tools/release_notes.py", "--plan", version)
        check(f"plan {version}: {' '.join(words)}", (code == 0) == good and all(word in said for word in words), said)

    commit(folder, "feat: draw a table\n\n- add Table")
    plan("0.1.0", "Version 0.1.0, the first one: 1 is new.")
    run(folder, "git", "tag", "v0.1.0")
    plan("0.1.1", "nothing has changed since v0.1.0", good=False)
    commit(folder, "docs: explain the colors\n\n- add a page")
    plan("0.1.1", "Version 0.1.1, after 0.1.0: only small things have changed.")
    commit(folder, "fix: keep the frame\n\n- close it")
    commit(folder, "feat: draw a chart\n\n- add Chart")
    commit(folder, "feat: draw a tree\n\n- add Tree")
    plan("0.2.0", "Version 0.2.0, after 0.1.0: 2 are new and 1 repairs something.")
    plan("1.0.0", "Version 1.0.0, after 0.1.0", "The rules in AGENTS.md give 0.2.0.")
    for version, why in (("two", '"two" is no version'), ("0.1.0", "v0.1.0 exists already"), ("0.0.9", "0.0.9 is older than 0.1.0, the next one is 0.2.0")):
        plan(version, why, good=False)
    commit(folder, "refactor!: rename a method\n\n- use one name\n\nBREAKING CHANGE: Look is Style now")
    plan("0.1.1", "1 change breaks programs, so it has to be 0.2.0 or more, not 0.1.1", good=False)
    plan("0.2.0", 'docs/MIGRATION.md has no part "## From 0.1 to 0.2"', good=False)
    check("no link to a guide that says nothing", "MIGRATION" not in notes(folder), notes(folder))
    write(folder, "docs/MIGRATION.md", "# From one version to the next\n\n## From 0.1 to 0.2\n\nWrite Style.\n", "docs: say how to come to the next version\n\n- add a guide")
    plan("0.2.0", "Version 0.2.0, after 0.1.0: 1 change breaks programs, 2 are new and 1 repairs something.")
    plan("1.0.0", 'has no part "## From 0.1 to 1"', good=False)
    link = "**[From 0.1 to 0.2](https://github.com/Consolette/Consolette/wiki/Migration-guide#from-01-to-02)** shows every place with the old and the new code."
    shown = notes(folder)
    check("the notes show the way, below what breaks", "### 💥 You have to change something\n\n- rename a method (link)\n  Look is Style now\n\n" + link + "\n\n### ⭐ New" in shown, shown)
    before = open(os.path.join(folder, "CHANGELOG.md"), encoding="utf-8").read()
    write(folder, "CHANGELOG.md", before + "\n## Next\n\nCharts are here.\n\n- look at them\n\n## 0.1.0 – 2026-12-29\n\n- draw a table\n", "docs: say what matters in the next version\n\n- write some words")
    check("words of a person come first", notes(folder).startswith("Charts are here.\n\n- look at them\n\n### 💥 You have to change something\n"), notes(folder))
    code, said = run(folder, sys.executable, "tools/release_notes.py", "--release", "0.2.0")
    changelog = open(os.path.join(folder, "CHANGELOG.md"), encoding="utf-8").read()
    check("the changelog takes them over", code == 0 and "## Next" not in changelog and re.search(r"^The newest version first\.\n\n## 0\.2\.0 – [\d-]+\n\nCharts are here\.\n\n- look at them\n\n### 💥", changelog, re.M)
          and changelog.endswith("...v0.2.0)\n\n## 0.1.0 – 2026-12-29\n\n- draw a table\n"), said + changelog)
    check("the link to the guide stands there too", link in changelog, changelog)
    run(folder, "git", "add", "-A")
    commit(folder, "chore(release): publish version 0.2.0\n\n- write it")
    run(folder, "git", "tag", "v0.2.0")
    written = changelog[changelog.index("Charts are here"):changelog.index("\n\n## 0.1.0")]
    code, said = run(folder, sys.executable, "tools/release_notes.py", "v0.2.0")
    check("GitHub shows what the changelog says", code == 0 and said.strip() == written, said)
    commit(folder, "fix: keep the color\n\n- give it back")
    run(folder, "git", "tag", "v1.0.0-beta")
    commit(folder, "fix!: end with 2\n\n- change it\n\nBREAKING CHANGE: it ends with 2")
    write(folder, "docs/MIGRATION.md", "## From 0.2 to 1\n\nAsk for 2.\n", "docs: say how to come to 1.0\n\n- write it")
    plan("1.0.0-beta.2", "Version 1.0.0-beta.2, after 1.0.0-beta: 1 change breaks programs")
    plan("1.0.0", "Version 1.0.0, after 1.0.0-beta: 1 change breaks programs")


def test_messages():
    folder = repository("messages")
    good = ["feat(table): group rows\n\n- add GroupBy", "fix: repair a crash\n\n- ask the clock once\n  and only then\n\nCloses #12",
            "docs: link https\n\n- https://example.com/a/very/long/address/that/nobody/can/break/into/two/lines/at/all", "Merge branch 'main'", 'Revert "feat: x"',
            "refactor!: rename\n\n- use one name\n\nBREAKING CHANGE: Look is Style"]
    bad = {"Add a table": "has to look like", "feature(table): add rows\n\n- add": "is no type", "feat(table): add rows": "a list", "feat: Add rows\n\n- add": "small letter",
           "feat: add rows.\n\n- add": "period", "feat: add rows\n- add": "empty line", "feat: " + "a" * 70 + "\n\n- add": "76 characters",
           "fix!: rename\n\n- use one name": "BREAKING CHANGE", "fix: repair\n\n- " + "word " * 20: "more than 72"}
    for message in good:
        code, said = run(folder, "git", "commit", "--quiet", "--allow-empty", "-m", message)
        check(f"accepted: {message.splitlines()[0]}", code == 0, said)
    for message, why in bad.items():
        code, said = run(folder, "git", "commit", "--quiet", "--allow-empty", "-m", message)
        check(f"refused: {message.splitlines()[0]}", code != 0 and why in said, said)


def test_check():
    """tools/check.sh starts its parts in one place and reads the results in another one."""
    text = open(os.path.join(ROOT, "tools", "check.sh")).read()
    started = re.findall(r"^run (\w+)", text, re.M)
    looked = re.search(r"^for name in (.+); do$", text, re.M)[1].split()
    check("check.sh looks at the result of every part", len(started) > 20 and sorted(started) == sorted(looked), f"only on one side: {set(started) ^ set(looked)}")
    github = {name: open(os.path.join(ROOT, ".github", "workflows", name)).read() for name in ("build.yml", "pages.yml", "release.yml")}
    here, there = (re.findall(r"dotnet test (.*)", one) for one in (text, github["build.yml"]))
    check("GitHub runs the tests like check.sh", len(there) == 1 and [one.replace(" --nologo", "") for one in here] == there, f"{here} {there}")
    jobs = {f"{name}: {job}": body for name, one in github.items() for job, body in re.findall(r"^  ([\w-]+):\n((?:    .*\n|\n)+)", one[one.index("\njobs:"):], re.M)}
    endless = [job for job, body in jobs.items() if "\n    runs-on:" in "\n" + body and "\n    timeout-minutes:" not in body]
    check("every job on GitHub has a time limit", len(jobs) > 10 and not endless, f"{len(jobs)} jobs, without a limit: {endless}")


def test_page():
    """On a Mac every start of Chrome shows an icon in the Dock, so a commit that has nothing to do with a page does not start it."""
    sys.path.insert(0, os.path.join(ROOT, "tests", "remote"))
    from serve_check import matters
    for name in ("src/Consolette/Remote/Page/Keys.js", "src/Consolette/Table/Table.cs", "tests/remote/serve_check.py", "global.json"):
        check(f"Chrome looks at a page after a change of {name}", matters(["README.md", name]))
    for name in ("README.md", "src/Consolette.Cli/Program.cs", "tests/Consolette.Tests/TableTests.cs", "samples/Consolette.Showcase/Program.cs", ""):
        check(f"Chrome does not start after a change of {name or 'nothing'}", not matters([name]))
    changed = os.path.join(WORK, "changed.txt")
    with open(changed, "w") as file:
        file.write("README.md\ndocs/GUIDE.md\n")
    code, said = run(ROOT, sys.executable, "tests/remote/serve_check.py", "--changed", changed)
    check("nothing to do is green", code == 0 and "Chrome does not start" in said, said)


def test_one_check_at_a_time():
    """A second check waits for the first one, also in another working folder. Here the build only takes its time and fails."""
    if not (shutil.which("lockf") or shutil.which("flock")):
        return
    log, temp = os.path.join(WORK, "builds"), os.path.join(WORK, "temp")
    os.makedirs(temp)
    with open(os.path.join(WORK, "bin", "dotnet"), "w") as dotnet:
        dotnet.write(f'#!/bin/sh\necho begin >> "{log}"; cat ../changed.txt >> "{log}.changed"; sleep 0.7; echo end >> "{log}"; exit 1\n')
    os.chmod(os.path.join(WORK, "bin", "dotnet"), 0o755)
    env = {**{name: value for name, value in ENV.items() if name != "CONSOLETTE_CHECK_LOCKED"}, "TMPDIR": temp}
    checks = []
    for name in ("one", "two"):
        folder = repository(name)
        shutil.copy(os.path.join(ROOT, "tools", "check.sh"), os.path.join(folder, "tools", "check.sh"))
        run(folder, "git", "add", "-A")
        checks.append(subprocess.Popen(["tools/check.sh"], cwd=folder, env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True))
    said = [one.communicate(timeout=60)[0] for one in checks]
    os.remove(os.path.join(WORK, "bin", "dotnet"))
    builds = open(log).read().split()
    check("a check waits for another one", builds == ["begin", "end"] * 2, f"{builds}\n{said}")
    check("a check knows what the commit changes", open(log + ".changed").read() == "tools/check.sh\n" * 2, open(log + ".changed").read())
    check("both say what is wrong", all(one.returncode == 1 for one in checks) and all("RED, the build failed" in text for text in said), str(said))


def test_part_that_hangs():
    """A part that hangs ends after its time together with all that it has started, and says where it waited. So it does when somebody stops the check,
    also in the moment in which a part begins. The computer is so slow here that this moment is long."""
    folder, begun = repository("hangs"), os.path.join(WORK, "begun")
    shutil.copy(os.path.join(ROOT, "tools", "check.sh"), os.path.join(folder, "tools", "check.sh"))
    os.makedirs(os.path.join(folder, "tests", "terminal"))
    with open(os.path.join(folder, "tests", "terminal", "mouse_check.py"), "w") as file:
        file.write(f"""import os, time
child = os.spawnlp(os.P_NOWAIT, "sleep", "sleep", "300")
print("FAIL the first case")
with open({begun + ".new"!r}, "w") as file: file.write(f"{{os.getpid()}} {{child}}")
os.rename({begun + ".new"!r}, {begun!r})
def answer(): time.sleep(300)
answer()
""")
    run(folder, "git", "add", "-A")
    with open(os.path.join(WORK, "bin", "dotnet"), "w") as dotnet:
        # One of the unit tests hangs too. Only with this option dotnet ends it after a while, and then this is what it says.
        dotnet.write("""#!/bin/sh
case "$*" in "test "*" --blame-hang-timeout "*) printf 'The test running when the crash occurred: \\nShop.Tests.A_cart\\n1\\n2\\n3\\n4\\n5\\n6\\n7\\n8\\n9\\n'; exit 1;; esac
""")
    os.chmod(os.path.join(WORK, "bin", "dotnet"), 0o755)
    slow = os.path.join(WORK, "slow")
    os.makedirs(slow)
    with open(os.path.join(slow, "sitecustomize.py"), "w") as file:
        file.write("""import subprocess, time
class Slow(subprocess.Popen):
    def __init__(self, *command, **more):
        super().__init__(*command, **more)
        time.sleep(1.5)
subprocess.Popen = Slow
""")

    def start(limit, **more):
        env = {**ENV, "TMPDIR": temp, "CONSOLETTE_CHECK_LOCKED": "1", "CONSOLETTE_CHECK_LIMIT": str(limit), **more}
        return subprocess.Popen(["tools/check.sh"], cwd=folder, env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, start_new_session=True,
                                preexec_fn=lambda: signal.signal(signal.SIGINT, signal.SIG_DFL))  # a shell takes Ctrl+C away from "python3 release_check.py &"

    def is_over():
        """Nothing of the part is left. A program that nobody waits for any more needs a moment to go."""
        for process in map(int, open(begun).read().split()):
            for attempt in range(100):
                try:
                    os.kill(process, 0)
                except ProcessLookupError:
                    break
                time.sleep(0.05)
            else:
                return False
        return not os.listdir(temp)

    temp = os.path.join(WORK, "parts")
    os.makedirs(temp)
    one = start(8)  # a busy computer needs some time until the part really waits
    said = one.communicate(timeout=60)[0]
    check("a part that hangs is red", one.returncode == 1 and "check: mouse RED" in said and "it did not end in 8 seconds" in said, said)
    check("it says where it waited, and what it has said before", "FAIL the first case" in said and "in answer" in said and "KeyboardInterrupt" in said, said)
    check("a unit test that hangs is red, with its name", "check: tests RED" in said and "Shop.Tests.A_cart" in said, said)
    check("nothing of it is left", is_over(), f"{open(begun).read()} {os.listdir(temp)}")
    for name, stop in (("somebody stops", lambda one: one.terminate()), ("ends with Ctrl+C", lambda one: os.killpg(one.pid, signal.SIGINT))):
        for moment, more in ("", {}), (" while its parts begin", {"PYTHONPATH": slow}):
            os.remove(begun)
            one = start(300, **more)
            until = time.time() + 30
            while not os.path.exists(begun) and time.time() < until: time.sleep(0.02)
            if not more: time.sleep(0.5)
            stop(one)
            said = one.communicate(timeout=60)[0]
            check(f"a check that {name}{moment} leaves nothing", one.returncode == 1 and "check: mouse" not in said and is_over(),
                  f"{one.returncode} {open(begun).read()} {os.listdir(temp)} {said}")
    os.remove(os.path.join(WORK, "bin", "dotnet"))


def test_release():
    folder = repository("release")
    commit(folder, "feat: draw a table\n\n- add Table")
    run(folder, "git", "push", "--quiet", "origin", "main")
    before = run(folder, "git", "rev-parse", "HEAD")[1]
    code, said = run(folder, "sh", "tools/release.sh", keys="y\n")
    check("without the user of nuget.org nothing happens", code == 1 and "CONTRIBUTING.md" in said and run(folder, "git", "rev-parse", "HEAD")[1] == before, said)
    with open(USER, "w") as file:
        file.write("ann\n")
    code, said = run(folder, "sh", "tools/release.sh", keys="\n")
    check("without a yes nothing happens", code == 1 and "nothing was changed" in said and "GitHub, nuget.org, Homebrew and winget" in said and run(folder, "git", "rev-parse", "HEAD")[1] == before, said)
    check("it proposes a version and says why", said.startswith("Version 0.1.0, the first one: 1 is new.\n") and "Publish it as 0.1.0? [y/N, or another version]" in said, said)
    code, said = run(folder, "sh", "tools/release.sh", keys="")
    check("an input that ends is no yes", code == 1 and "nothing was changed" in said, said)
    code, said = run(folder, "sh", "tools/release.sh", keys="y\n")
    check("a release", code == 0 and "v0.1.0 is on its way" in said, said)
    check("the tag is on GitHub", "refs/tags/v0.1.0" in run(folder, "git", "ls-remote", "origin")[1])
    check("the commit is on main", run(folder, "git", "rev-parse", "HEAD")[1] == run(folder, "git", "rev-parse", "origin/main")[1])
    changelog = open(os.path.join(folder, "CHANGELOG.md"), encoding="utf-8").read()
    check("the changelog", re.search(r"^The newest version first\.\n\n## 0\.1\.0 – \d{4}-\d\d-\d\d\n\n### ⭐ New\n\n- draw a table ", changelog, re.M), changelog)
    commit(folder, "fix: keep the frame\n\n- close it")
    code, said = run(folder, "sh", "tools/release.sh", keys="y\n")
    check("a commit that is not on GitHub is refused", code == 1 and "not the same as on GitHub" in said, said)
    run(folder, "git", "push", "--quiet", "origin", "main")
    code, said = run(folder, "sh", "tools/release.sh", "v1.0.0", keys="yes\n")
    check("a version of your own", code == 0 and "refs/tags/v1.0.0" in run(folder, "git", "ls-remote", "origin")[1], said)
    changelog = open(os.path.join(folder, "CHANGELOG.md"), encoding="utf-8").read()
    check("the newest version stands first", re.findall(r"^## (\S+)", changelog, re.M) == ["1.0.0", "0.1.0"] and changelog.count("keep the frame") == 1, changelog)
    project = open(os.path.join(folder, "Directory.Build.props"), encoding="utf-8").read()
    check("the version of the packages", project.count("<Version>1.0.0</Version>") == 1)
    commit(folder, "fix: keep the color\n\n- give it back")
    run(folder, "git", "push", "--quiet", "origin", "main")
    code, said = run(folder, "sh", "tools/release.sh", keys="0.9.0\n1.1\nv1.1.0\ny\n")
    check("another version is an answer, and a wrong one is asked again", code == 0 and "0.9.0 is older than 1.0.0" in said and '"1.1" is no version' in said
          and "Publish it as 1.0.1?" in said and "Publish it as 1.1.0?" in said and "v1.1.0 is on its way" in said, said)
    commit(folder, "fix!: take the frame away\n\n- remove it\n\nBREAKING CHANGE: there is no Frame")
    run(folder, "git", "push", "--quiet", "origin", "main")
    before = run(folder, "git", "rev-parse", "HEAD")[1]
    code, said = run(folder, "sh", "tools/release.sh", keys="y\n")
    check("what breaks programs waits for its guide", code == 1 and 'docs/MIGRATION.md has no part "## From 1 to 2"' in said and run(folder, "git", "rev-parse", "HEAD")[1] == before, said)
    code, said = run(folder, "sh", "tools/release.sh", "1.0.0", keys="y\n")
    check("the same version twice is refused", code == 1 and "exists already" in said, said)
    code, said = run(folder, sys.executable, "tools/release_notes.py", "--release", "one")
    check("a word is no version", code == 1 and "is no version" in said, said)


def test_workflows():
    """dotnet takes every variable for a property of the project, so VERSION=v1.0.0 is a version that it cannot read."""
    properties = {"version", "versionprefix", "versionsuffix", "packageversion", "configuration", "platform", "outputpath", "targetframework", "runtimeidentifier"}
    for file in sorted(glob.glob(os.path.join(ROOT, ".github", "workflows", "*.yml"))):
        text = open(file, encoding="utf-8").read()
        names = [name for block in re.findall(r"^( *)env:.*\n((?:\1 +.*\n|\n)+)", text, re.M) for name in re.findall(r"^ *(\w+):", block[1], re.M)]
        check(f"{os.path.basename(file)}: no variable is a property of a project", not properties & {name.lower() for name in names}, str(names))


try:
    test_check(), test_page(), test_one_check_at_a_time(), test_part_that_hangs(), test_notes(), test_plan(), test_messages(), test_ship(), test_release(), test_workflows()
finally:
    shutil.rmtree(WORK, ignore_errors=True)
print(f"release_check: {count} checks, {len(failures)} FAILED")
sys.exit(1 if failures else 0)
