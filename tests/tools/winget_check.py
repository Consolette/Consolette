#!/usr/bin/env python3
"""Tries the script that brings the command "cui" to winget.

usage: python3 tests/tools/winget_check.py

Here "gh" is a small GitHub of our own that remembers what it was asked for. winget itself checks and installs the files in
.github/workflows/release.yml, on Windows.
"""
import json, os, re, shutil, subprocess, sys, tempfile

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
WORK = tempfile.mkdtemp(prefix="consolette-winget-")
STATE, ASKED = os.path.join(WORK, "github.json"), os.path.join(WORK, "asked.json")
failures, count = [], 0

GITHUB = f'''#!{sys.executable}
import json, sys
address, method = sys.argv[2], sys.argv[sys.argv.index("--method") + 1] if "--method" in sys.argv else "GET"
body = json.load(sys.stdin) if "--input" in sys.argv else None
state = json.load(open({STATE!r}))
with open({ASKED!r}, "a") as file: file.write(json.dumps([method, address, body]) + "\\n")
def say(answer): print(json.dumps(answer)); json.dump(state, open({STATE!r}, "w")); sys.exit(0)
def no(text): print(text, file=sys.stderr); sys.exit(1)
theirs, ours = "repos/microsoft/winget-pkgs", "repos/Consolette/winget-pkgs"
if state.get("refuses") and method != "GET": no("gh: Resource not accessible (HTTP 403)")
if address.startswith(theirs + "/contents/"):
    path = address.split("/contents/")[1]
    say([]) if any(one == path or one.startswith(path + "/") for one in state["has"]) else no("gh: Not Found (HTTP 404)")
if address.startswith(theirs + "/pulls?"): say([one for one in state["pulls"] if one["head"] == address.split("&head=")[1]])
if address.startswith("search/issues"): say({{"items": state["others"]}})
if address == theirs + "/forks": state["copy"] = 2; say({{}})
if address == ours: say({{"permissions": {{"push": state.get("may", True)}}}}) if state["copy"] else no("gh: Not Found (HTTP 404)")
if address == ours + "/git/ref/heads/master":
    if state["copy"] != 1: state["copy"] -= 1; json.dump(state, open({STATE!r}, "w")); no("gh: Not Found (HTTP 404)")
    say({{"object": {{"sha": "base"}}}})
if address == ours + "/git/commits/base": say({{"tree": {{"sha": "base-tree"}}}})
if address == ours + "/git/trees": say({{"sha": "tree"}})
if "--include" in sys.argv:
    if state["key"] is None: no("gh: Bad credentials (HTTP 401)")
    print("HTTP/2.0 200 OK", *state["key"], "", sep="\\n")
if address == "user": say({{"login": "ann", "id": 7, "name": "Ann Example", "email": "ann@example.com"}})
if address == ours + "/git/commits": say({{"sha": "commit"}})
if address.startswith(ours + "/git/ref/heads/cui-"): say({{}}) if address.split("heads/")[1] in state["branches"] else no("gh: Not Found (HTTP 404)")
if address == ours + "/git/refs": state["branches"].append(body["ref"].split("heads/")[1]); say({{}})
if address.startswith(ours + "/git/refs/heads/cui-") and method == "PATCH": say({{}})
if address == theirs + "/pulls":
    state["pulls"].append({{"head": body["head"], "html_url": "https://github.com/microsoft/winget-pkgs/pull/1"}}); say(state["pulls"][-1])
no("gh: nobody knows " + address)
'''


def check(name, good, more=""):
    global count
    count += 1
    if not good:
        failures.append(name)
        print(f"[FAIL] {name}\n{more}")


def read(*path):
    with open(os.path.join(ROOT, *path), encoding="utf-8") as file:
        return file.read()


def winget(*arguments):
    env = {**os.environ, "PATH": WORK + os.pathsep + os.environ["PATH"], "WINGET_WAIT": "0"}
    done = subprocess.run([sys.executable, os.path.join(ROOT, "tools", "winget.py"), *arguments], capture_output=True, text=True, encoding="utf-8", env=env, stdin=subprocess.DEVNULL)
    return done.returncode, done.stdout + done.stderr


def make(version, sums):
    with open(os.path.join(WORK, "checksums.txt"), "w", encoding="utf-8") as file:
        file.write("".join(f"{value}  {name}\n" for name, value in sums.items()))
    folder = os.path.join(WORK, "files", version)
    shutil.rmtree(folder, ignore_errors=True)
    return folder, *winget("make", version, os.path.join(WORK, "checksums.txt"), folder)


def send(folder, *more, **state):
    """Gives (exit code, what was said, what GitHub was asked to change)."""
    with open(STATE, "w") as file:
        json.dump({"has": [], "pulls": [], "others": [], "branches": [], "copy": 1, **state}, file)
    open(ASKED, "w").close()
    code, said = winget("send", folder, *more)
    with open(ASKED) as file:
        return code, said, [one for one in map(json.loads, file) if one[0] != "GET"]


def key(heads, **state):
    """Gives (exit code, what was said, what GitHub was asked to change)."""
    with open(STATE, "w") as file:
        json.dump({"key": heads, "copy": 1, **state}, file)
    open(ASKED, "w").close()
    code, said = winget("key")
    with open(ASKED) as file:
        return code, said.strip(), [one for one in map(json.loads, file) if one[0] != "GET"]


with open(os.path.join(WORK, "gh"), "w", encoding="utf-8") as file:
    file.write(GITHUB)
os.chmod(file.name, 0o755)

# The files that a release really builds: what has another name could not be installed.
release = read(".github", "workflows", "release.yml")
sums = {f"cui-{rid}.zip": f"{i + 10:x}" * 64 for i, rid in enumerate(re.findall(r"\{ rid: (win-\w+)", release))}
check("a release builds two files for Windows", len(sums) == 2, str(sums))
folder, code, said = make("1.2.3", {**sums, "cui-osx-arm64.tar.gz": "1" * 64})
check("the files are written", code == 0 and sorted(os.listdir(folder)) == ["Consolette.cui.installer.yaml", "Consolette.cui.locale.en-US.yaml", "Consolette.cui.yaml"], said)
texts = {name: open(os.path.join(folder, name), encoding="utf-8").read() for name in os.listdir(folder)}
check("the smallest one", texts["Consolette.cui.yaml"] == """# yaml-language-server: $schema=https://aka.ms/winget-manifest.version.1.28.0.schema.json

PackageIdentifier: Consolette.cui
PackageVersion: 1.2.3
DefaultLocale: en-US
ManifestType: version
ManifestVersion: 1.28.0
""", texts["Consolette.cui.yaml"])
found = re.findall(r"- Architecture: (\w+)\n  InstallerUrl: (.+)/(cui-.+)\n  InstallerSha256: (\w+)\n", texts["Consolette.cui.installer.yaml"])
address = "https://github.com/Consolette/Consolette/releases/download/v1.2.3"
check("every processor gets its own file with its checksum", found == [("x64", address, "cui-win-x64.zip", "A" * 64), ("arm64", address, "cui-win-arm64.zip", "B" * 64)], str(found))
check("the program in the file is the one of the release", "RelativeFilePath: cui.exe\n  PortableCommandAlias: cui\n" in texts["Consolette.cui.installer.yaml"])
check("the license and the notes of this version", "/blob/v1.2.3/LICENSE\n" in texts["Consolette.cui.locale.en-US.yaml"] and "/releases/tag/v1.2.3\n" in texts["Consolette.cui.locale.en-US.yaml"])
check("the address of the project is the one of the packages", "<RepositoryUrl>https://github.com/Consolette/Consolette</RepositoryUrl>" in read("Directory.Build.props"))
check("no tab and no blank at the end of a line", not re.search(r"\t| $", "".join(texts.values()), re.M))
for name, version, broken, why in (("an early version", "1.2.3-beta", sums, "is not a version like 0.2.0"), ("a file that is missing", "1.2.3", {"cui-win-x64.zip": "a" * 64}, "no checksum for cui-win-arm64.zip"),
                                   ("a checksum that is none", "1.2.3", {**sums, "cui-win-x64.zip": "abc"}, "no checksum for cui-win-x64.zip")):
    nothing, code, said = make(version, broken)
    check(f"{name}: says so and writes nothing", code != 0 and said.startswith("winget: ") and why in said and not os.path.exists(nothing), said)
folder, code, said = make("1.2.3", sums)

code, said, asked = send(folder, "--tried", copy=0)
check("the first version", code == 0 and "1.2.3 is on its way: https://github.com/microsoft/winget-pkgs/pull/1" in said, said)
check("first comes the copy, at the end the request", [address for _, address, _ in asked] == [
    "repos/microsoft/winget-pkgs/forks", *(f"repos/Consolette/winget-pkgs/git/{one}" for one in ("trees", "commits", "refs")), "repos/microsoft/winget-pkgs/pulls"], str(asked))
bodies = {address.split("/", 3)[-1]: body for _, address, body in asked}
check("the copy belongs to the organization", bodies["forks"] == {"organization": "Consolette", "default_branch_only": True}, str(bodies["forks"]))
check("three files in their folder, and nothing else changes", bodies["git/trees"]["base_tree"] == "base-tree"
      and {one["path"]: one["content"] for one in bodies["git/trees"]["tree"]} == {f"manifests/c/Consolette/cui/1.2.3/{name}": text for name, text in texts.items()}, str(bodies["git/trees"]))
check("the real name and the address of the person stay away", bodies["git/commits"]["author"] == bodies["git/commits"]["committer"] == {"name": "ann", "email": "7+ann@users.noreply.github.com"}
      and "Ann Example" not in str(asked) and "ann@example.com" not in str(asked), str(bodies["git/commits"]))
pull = bodies["pulls"]
check("the request", pull["title"] == "New package: Consolette.cui version 1.2.3" and pull["head"] == "Consolette:cui-1.2.3" and pull["base"] == "master", str(pull))
check("what Windows has tried is marked", "- [x] Validated" in pull["body"] and "- [x] Tested" in pull["body"], pull["body"])
check("nobody signs for a person", "- [ ] Signed the [Contributor" in pull["body"], pull["body"])

code, said, asked = send(folder, has=["manifests/c/Consolette/cui/1.2.2"])
pull = asked[-1][2]
check("the next version is an update", code == 0 and pull["title"] == "Update: Consolette.cui to 1.2.3" and "repos/microsoft/winget-pkgs/forks" not in str(asked), said + str(asked))
check("what nobody has tried is not marked", "- [ ] Validated" in pull["body"] and "- [ ] Tested" in pull["body"], pull["body"])
code, said, asked = send(folder, branches=["cui-1.2.3"])
check("a try that ended too early is finished", code == 0 and ["PATCH", "repos/Consolette/winget-pkgs/git/refs/heads/cui-1.2.3", {"sha": "commit", "force": True}] in asked and "is on its way" in said, said + str(asked))
for name, state, words in (("winget has it", {"has": ["manifests/c/Consolette/cui/1.2.3"]}, "winget has Consolette.cui 1.2.3 already"),
                           ("it was sent", {"pulls": [{"head": "Consolette:cui-1.2.3", "html_url": "https://example.com/5"}]}, "was sent already: https://example.com/5"),
                           ("somebody else has sent it", {"others": [{"title": "New version: Consolette.cui version 1.2.3", "html_url": "https://example.com/6"}]}, "somebody has sent Consolette.cui 1.2.3 already: https://example.com/6")):
    code, said, asked = send(folder, **state)
    check(f"{name}: nothing is sent twice", code == 0 and words in said and not asked, said + str(asked))
code, said, asked = send(folder, others=[{"title": "Update: Consolette.cui to 11.2.3", "html_url": "https://example.com/7"}, {"title": "Update: Other.Tool to 1.2.3", "html_url": "https://example.com/8"}])
check("another version and another program do not count", code == 0 and "is on its way" in said, said)
code, said, asked = send(folder, refuses=True)
check("a key that may not do it says why", code == 1 and said.startswith("winget: GitHub does not do repos/Consolette/winget-pkgs/git/trees") and "HTTP 403" in said, said)
with open(os.path.join(folder, "Consolette.cui.yaml"), "w", encoding="utf-8") as file:
    file.write(texts["Consolette.cui.yaml"].replace("1.2.3", "1.2.4"))
code, said, asked = send(folder)
check("files of two versions are not sent", code == 1 and "different versions: 1.2.3, 1.2.4" in said and not asked, said)
os.remove(os.path.join(folder, "Consolette.cui.yaml"))
code, said, asked = send(folder)
check("a file that is missing", code == 1 and "Consolette.cui.yaml is missing" in said and not asked, said)
for name, state, wanted in (
        ("a key with a last day", {"heads": ["X-Oauth-Scopes: public_repo", "Github-Authentication-Token-Expiration: 2027-04-01 15:02:03 UTC"]}, "The key for winget works, until 2027-04-01."),
        ("a key for always", {"heads": ["Date: Fri, 01 Jan 2027 15:02:03 GMT", "X-Oauth-Scopes: gist, repo"]}, "The key for winget works and has no last day."),
        ("a key before the first version", {"heads": ["X-Oauth-Scopes: public_repo"], "copy": 0}, "The key for winget works and has no last day.")):
    code, said, asked = key(**state)
    check(f"{name}: works and changes nothing", code == 0 and said == wanted and not asked, said + str(asked))
for name, state, why in (
        ("a wrong or old key", {"heads": None}, "GitHub does not take the key: gh: Bad credentials (HTTP 401)"),
        ("a key that may do too little", {"heads": ["X-Oauth-Scopes: gist, read:org"]}, "the key has to be a classic token with public_repo, this one has gist, read:org"),
        ("a classic key that may do nothing", {"heads": ["X-Oauth-Scopes: "]}, "the key has to be a classic token with public_repo, this one has none of these permissions"),
        ("a key of the other kind", {"heads": ["Date: Fri, 01 Jan 2027 15:02:03 GMT"]}, "the key has to be a classic token with public_repo, this one has none of these permissions"),
        ("a key of somebody else", {"heads": ["X-Oauth-Scopes: public_repo"], "may": False}, "the owner of the key may not write into Consolette/winget-pkgs")):
    code, said, asked = key(**state)
    check(f"{name}: says what is wrong", code == 1 and said == f"winget: {why}" and not asked, said + str(asked))
check("without words it says how it is used", winget()[0] == 1 and "usage: python3 tools/winget.py" in winget()[1])

job = re.search(r"^  winget:\n(.*?)(?=^  [\w#]|\Z)", release, re.M | re.S)[1]
tap = re.search(r"^  tap:\n(.*?)(?=^  [\w#]|\Z)", release, re.M | re.S)[1]
when = lambda text: re.search(r"    if: >-\n((?:      .*\n)+)", text)[1]
check("winget comes after the release, in the same cases as Homebrew", when(job) == when(tap) and "needs: [homebrew, publish]" in job, job)
steps = re.split(r"\n      - ", job)
sending = [i for i, step in enumerate(steps) if "winget.py send" in step]
trying = [i for i, step in enumerate(steps) if "winget install --manifest" in step and "winget validate --manifest" in step]
check("Windows checks and installs the files before they are sent", len(sending) == len(trying) == 1 and trying < sending, job)
rehearsal = steps[sending[0]].split("= v0.0.0-rehearsal ]; then\n")[1].split("\n          elif")[0]
check("a rehearsal tries the key and sends nothing", "winget.py key" in rehearsal and "winget.py send" not in rehearsal, rehearsal)
check("only the last step gets the key", release.count("secrets.WINGET_TOKEN") == 1 and "secrets.WINGET_TOKEN" in steps[sending[0]], job)

shutil.rmtree(WORK)
print(f"winget_check: {count} checks, {len(failures)} FAILED")
sys.exit(1 if failures else 0)
