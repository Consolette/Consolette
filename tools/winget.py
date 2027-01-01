#!/usr/bin/env python3
"""Brings a version of the command "cui" to winget, the package manager of Windows.

usage: python3 tools/winget.py make 0.2.0 checksums.txt <folder>   writes the three files that winget wants
       python3 tools/winget.py send <folder> [--tried]             asks Microsoft to take them
       python3 tools/winget.py key                                 says whether the key can do that, and changes nothing

checksums.txt is the file of the release. winget reads its packages from a repository of Microsoft, so a new version goes there as
a pull request from our copy of it. Microsoft tries it and takes it after some hours or days. --tried says that Windows has
checked and installed exactly these files. "send" uses gh with the key in GH_TOKEN, and it may be started again: nothing is sent twice.
"""
import datetime, json, os, re, subprocess, sys, time

REPOSITORY = "https://github.com/Consolette/Consolette"
PACKAGE, FORM = "Consolette.cui", "1.28.0"
THEIRS, OWNER, OURS = "microsoft/winget-pkgs", "Consolette", "Consolette/winget-pkgs"
PLACE = "manifests/c/Consolette/cui"
# What winget calls a processor, and the file for it.
PROCESSORS = {"x64": "win-x64", "arm64": "win-arm64"}
NAMES = [f"{PACKAGE}.yaml", f"{PACKAGE}.installer.yaml", f"{PACKAGE}.locale.en-US.yaml"]
WAIT = float(os.environ.get("WINGET_WAIT", "5"))  # seconds between two looks at a copy that GitHub still makes


def stop(why):
    raise SystemExit(f"winget: {why}")


def manifest(version, checksums, day):
    """The three files, with their names."""
    if not re.fullmatch(r"\d+\.\d+\.\d+", version):
        stop(f"{version} is not a version like 0.2.0")
    sums = {name.lstrip("*"): value for value, name in (line.split() for line in checksums.splitlines() if line.strip())}

    def file(kind, text):
        return (f"# yaml-language-server: $schema=https://aka.ms/winget-manifest.{kind}.{FORM}.schema.json\n\n"
                f"PackageIdentifier: {PACKAGE}\nPackageVersion: {version}\n{text}ManifestType: {kind}\nManifestVersion: {FORM}\n")

    installers = ""
    for processor, rid in PROCESSORS.items():
        name = f"cui-{rid}.zip"
        if not re.fullmatch("[0-9a-f]{64}", sums.get(name, "")):
            stop(f"no checksum for {name}")
        installers += f"- Architecture: {processor}\n  InstallerUrl: {REPOSITORY}/releases/download/v{version}/{name}\n  InstallerSha256: {sums[name].upper()}\n"
    return dict(zip(NAMES, (
        file("version", "DefaultLocale: en-US\n"),
        file("installer", f"""InstallerType: zip
NestedInstallerType: portable
NestedInstallerFiles:
- RelativeFilePath: cui.exe
  PortableCommandAlias: cui
ReleaseDate: {day}
Installers:
{installers}"""),
        file("defaultLocale", f"""PackageLocale: en-US
Publisher: Consolette
PublisherUrl: https://github.com/Consolette
PublisherSupportUrl: {REPOSITORY}/issues
PackageName: cui
PackageUrl: https://consolette.github.io/Consolette/shells.html
License: MIT
LicenseUrl: {REPOSITORY}/blob/v{version}/LICENSE
ShortDescription: Tables, charts, questions and progress for shell scripts.
Description: |-
  cui draws tables, charts, trees, colored code and progress bars, and asks questions in shell scripts.
  It works in PowerShell, bash, zsh and fish, and needs nothing else to be installed.
Moniker: cui
Tags:
- cli
- console
- powershell
- shell
- table
- terminal
ReleaseNotesUrl: {REPOSITORY}/releases/tag/v{version}
"""))))


def make(version, checksums, folder):
    with open(checksums, encoding="utf-8") as sums:
        files = manifest(version, sums.read(), datetime.date.today().isoformat())
    os.makedirs(folder, exist_ok=True)
    for name, text in files.items():
        with open(os.path.join(folder, name), "w", encoding="utf-8", newline="\n") as file:
            file.write(text)
        print(f"{name}\n\n{text}")


def ask(address, body=None, method=None, missing=False):
    """Asks GitHub. With missing=True the answer to something that is not there is None."""
    command = ["gh", "api", address, *(["--method", method or "POST", "--input", "-"] if body is not None else [])]
    done = subprocess.run(command, input=None if body is None else json.dumps(body), stdin=subprocess.DEVNULL if body is None else None,
                          capture_output=True, text=True, encoding="utf-8")
    if done.returncode == 0:
        return json.loads(done.stdout) if done.stdout.strip() else {}
    if missing and "HTTP 404" in done.stderr:
        return None
    return stop(f"GitHub does not do {' '.join(command[2:5])}: {done.stderr.strip()} {done.stdout.strip()}")


def copy():
    """The newest commit in our copy of their repository. The first time GitHub makes the copy, and that needs some minutes."""
    if ask(f"repos/{OURS}", missing=True) is None:
        print(f"GitHub makes the copy {OURS}")
        ask(f"repos/{THEIRS}/forks", {"organization": OWNER, "default_branch_only": True})
    for _ in range(120):
        found = ask(f"repos/{OURS}/git/ref/heads/master", missing=True)
        if found:
            return found["object"]["sha"]
        time.sleep(WAIT)
    return stop(f"{OURS} is not ready after ten minutes, start this again later")


def key():
    """Tries the key in GH_TOKEN before a release needs it: GitHub knows it, it is of the right kind, and it can write into our copy."""
    done = subprocess.run(["gh", "api", "user", "--include"], stdin=subprocess.DEVNULL, capture_output=True, text=True, encoding="utf-8")
    if done.returncode != 0:
        stop(f"GitHub does not take the key: {done.stderr.strip()}")
    heads = {name.lower(): value.strip() for name, mark, value in (line.partition(":") for line in done.stdout.split("\n\n")[0].splitlines()) if mark}
    scopes = [one.strip() for one in heads.get("x-oauth-scopes", "").split(",") if one.strip()]
    if not {"public_repo", "repo"} & set(scopes):
        stop(f"the key has to be a classic token with public_repo, this one has {', '.join(scopes) or 'none of these permissions'}")
    ours = ask(f"repos/{OURS}", missing=True)
    if ours is not None and not ours["permissions"]["push"]:
        stop(f"the owner of the key may not write into {OURS}")
    end = heads.get("github-authentication-token-expiration", "")
    return print(f"The key for winget works{f', until {end[:10]}' if end else ' and has no last day'}.")


def request(version, new, tried):
    """The title and the text, in the form that they ask for. Only what was really done has a mark."""
    mark = "x" if tried else " "
    return (f"New package: {PACKAGE} version {version}" if new else f"Update: {PACKAGE} to {version}"), f"""## 📖 Description

{PACKAGE} {version}, made by the release of {REPOSITORY}/releases/tag/v{version}

## ✅ Checklist

- [ ] Signed the [Contributor License Agreement](https://cla.opensource.microsoft.com)

## 📦 Manifest Checklist

- [x] Checked that there aren't other open [pull requests](https://github.com/{THEIRS}/pulls) for the same manifest update/change
- [x] This PR only modifies one (1) manifest
- [{mark}] Validated manifest locally with `winget validate --manifest <path>`
- [{mark}] Tested manifest locally with `winget install --manifest <path>`
- [x] Manifest conforms to the [1.28 schema](https://github.com/{THEIRS}/tree/master/doc/manifest/schema/{FORM})
"""


def send(folder, tried):
    files = {}
    for name in NAMES:
        path = os.path.join(folder, name)
        if not os.path.exists(path):
            stop(f"{path} is missing, \"make\" writes it")
        with open(path, encoding="utf-8") as file:
            files[name] = file.read()
    versions = {re.search(r"^PackageVersion: (.+)$", text, re.M)[1] for text in files.values()}
    if len(versions) != 1:
        stop(f"the files are for different versions: {', '.join(sorted(versions))}")
    version = versions.pop()
    branch, title = f"cui-{version}", None

    if ask(f"repos/{THEIRS}/contents/{PLACE}/{version}", missing=True) is not None:
        return print(f"winget has {PACKAGE} {version} already")
    for one in ask(f"repos/{THEIRS}/pulls?state=all&head={OWNER}:{branch}"):
        return print(f"{PACKAGE} {version} was sent already: {one['html_url']}")
    words = f"repo:{THEIRS} is:pr is:open in:title {PACKAGE} {version}".replace(" ", "+")
    for one in ask(f"search/issues?q={words}")["items"]:
        if f"{PACKAGE} " in one["title"] and version in re.findall(r"\d+(?:\.\d+)+", one["title"]):
            return print(f"somebody has sent {PACKAGE} {version} already: {one['html_url']}")

    new = ask(f"repos/{THEIRS}/contents/{PLACE}", missing=True) is None
    title, text = request(version, new, tried)
    base = copy()
    tree = ask(f"repos/{OURS}/git/trees", {"base_tree": ask(f"repos/{OURS}/git/commits/{base}")["tree"]["sha"], "tree": [
        {"path": f"{PLACE}/{version}/{name}", "mode": "100644", "type": "blob", "content": content} for name, content in files.items()]})["sha"]
    who = ask("user")  # without these words GitHub would write the real name and the address of the person into the commit
    author = {"name": who["login"], "email": f"{who['id']}+{who['login']}@users.noreply.github.com"}
    commit = ask(f"repos/{OURS}/git/commits", {"message": title, "tree": tree, "parents": [base], "author": author, "committer": author})["sha"]
    if ask(f"repos/{OURS}/git/ref/heads/{branch}", missing=True) is None:
        ask(f"repos/{OURS}/git/refs", {"ref": f"refs/heads/{branch}", "sha": commit})
    else:  # left by a try that ended before the request
        ask(f"repos/{OURS}/git/refs/heads/{branch}", {"sha": commit, "force": True}, "PATCH")
    made = ask(f"repos/{THEIRS}/pulls", {"title": title, "body": text, "head": f"{OWNER}:{branch}", "base": "master", "maintainer_can_modify": False})
    return print(f"{PACKAGE} {version} is on its way: {made['html_url']}")


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    args = sys.argv[1:]
    if args[:1] == ["make"] and len(args) == 4:
        make(*args[1:])
    elif args[:1] == ["send"] and len(args) in (2, 3) and args[2:] in ([], ["--tried"]):
        send(args[1], args[2:] == ["--tried"])
    elif args == ["key"]:
        key()
    else:
        raise SystemExit(__doc__)
