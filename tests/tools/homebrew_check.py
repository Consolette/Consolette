#!/usr/bin/env python3
"""Tries tools/homebrew.py, which writes the Homebrew formula of the command "cui".

usage: python3 tests/tools/homebrew_check.py

Homebrew itself installs the formula in .github/workflows/release.yml, before a release is published.
"""
import os, re, shutil, subprocess, sys, tempfile

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
WORK = tempfile.mkdtemp(prefix="consolette-homebrew-")
failures, count = [], 0


def check(name, good, more=""):
    global count
    count += 1
    if not good:
        failures.append(name)
        print(f"[FAIL] {name}\n{more}")


def read(*path):
    with open(os.path.join(ROOT, *path), encoding="utf-8") as file:
        return file.read()


def make(version, sums, *more):
    file = os.path.join(WORK, "checksums.txt")
    with open(file, "w", encoding="utf-8") as out:
        out.write(sums)
    done = subprocess.run([sys.executable, os.path.join(ROOT, "tools", "homebrew.py"), version, file, *more], capture_output=True, text=True, encoding="utf-8")
    return done.returncode, done.stdout, done.stderr


# The files that a release really builds: what is missing in the formula could not be installed.
built = re.findall(r"\{ rid: ([\w-]+)", read(".github", "workflows", "release.yml"))
packed = [f"cui-{rid}." + ("zip" if rid.startswith("win") else "tar.gz") for rid in built]
sums = {file: f"{i + 1:x}" * 64 for i, file in enumerate(packed)}
check("a release builds six files", len(packed) == 6, str(packed))

for style, line in (("shasum", "{1}  {0}\n"), ("a binary file", "{1} *{0}\n")):
    code, text, error = make("1.2.3", "".join(line.format(*pair) for pair in sums.items()))
    check(f"{style}: ends well", code == 0, error)
    found = re.findall(r'url "([^"]+)/(cui-[^"/]+)"\n +sha256 "([0-9a-f]+)"', text)
    check(f"{style}: every file for macOS and Linux with its own checksum", {f: s for _, f, s in found} == {f: s for f, s in sums.items() if "win" not in f}, text)
    check(f"{style}: the files of this version", {a for a, _, _ in found} == {"https://github.com/Consolette/Consolette/releases/download/v1.2.3"}, text)

places = re.findall(r"on_(macos|linux) do\n(.*?)\n  end", text, re.S)
right = {(system, chip, rid) for system, inside in places for chip, rid in re.findall(r"on_(arm|intel) do\n +url \"[^\"]+/cui-([\w-]+)\.tar\.gz", inside)}
check("every computer gets its own file", right == {("macos", "arm", "osx-arm64"), ("macos", "intel", "osx-x64"), ("linux", "arm", "linux-arm64"), ("linux", "intel", "linux-x64")}, text)
check("the version", '  version "1.2.3"\n' in text, text)
about = re.search(r'desc "([^"]+)"', text).group(1)
check("a description that Homebrew accepts", len(about) < 80 and about[0].isupper() and about[-1] != "." and "cui" not in about.lower(), about)
check("the address of the project is the one of the packages", f"<RepositoryUrl>{re.search(r'release of (https[^ ]+)[.] ', text).group(1)}</RepositoryUrl>" in read("Directory.Build.props"), text)

if shutil.which("ruby"):
    done = subprocess.run(["ruby", "-c"], input=text, capture_output=True, text=True)
    check("Ruby can read it", done.returncode == 0, done.stdout + done.stderr)

code, text, error = make("1.2.3", "".join(f"{s}  {f}\n" for f, s in sums.items()), "file:///tmp/files/")
check("another address for a rehearsal", code == 0 and 'url "file:///tmp/files/cui-osx-arm64.tar.gz"' in text, text + error)
for name, version, broken in (("a version that is none", "latest", sums), ("a file that is missing", "1.2.3", {f: s for f, s in sums.items() if "linux-x64" not in f}),
                              ("a checksum that is none", "1.2.3", {**sums, "cui-osx-x64.tar.gz": "abc"})):
    code, text, error = make(version, "".join(f"{s}  {f}\n" for f, s in broken.items()))
    check(f"{name}: says so and prints no formula", code != 0 and error.startswith("homebrew: ") and not text, f"{code} {text}{error}")

check("the documents name the right command", "brew install consolette/tap/cui" in read("docs", "SHELLS.md"))

shutil.rmtree(WORK)
print(f"homebrew_check: {count} checks, {len(failures)} FAILED")
sys.exit(1 if failures else 0)
