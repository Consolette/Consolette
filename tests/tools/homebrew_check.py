#!/usr/bin/env python3
"""Tries the scripts that make the files of a release and the Homebrew formula of the command "cui".

usage: python3 tests/tools/homebrew_check.py

Here "dotnet" and "brew" only write down what they were asked for. The real ones do it in .github/workflows/release.yml, before a
release is published.
"""
import os, re, shutil, subprocess, sys, tarfile, tempfile, zipfile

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
release = read(".github", "workflows", "release.yml")
built = re.findall(r"(?:\{ rid: |build_cui\.sh )((?:osx|linux|win)-\w+)", release)
packed = [f"cui-{rid}." + ("zip" if rid.startswith("win") else "tar.gz") for rid in built]
sums = {file: f"{i + 1:x}" * 64 for i, file in enumerate(packed)}
check("a release builds six files", len(packed) == len(set(packed)) == 6, str(packed))
check("one computer with macOS is enough for a release, GitHub has few", release.count("macos-") == 1, release)
jobs = re.findall(r"^  ([\w-]+):\n(.*?)(?=^  [\w#]|\Z)", release[release.index("\njobs:\n") + 7:], re.M | re.S)
before = {name for name, _ in jobs} - {"checks", "publish", "nuget", "tap", "winget"}
needs = {name: set(re.findall(r"[\w-]+", re.search(r"needs: (.+)", text).group(1))) for name, text in jobs if "needs:" in text}
check("nothing is published before everything was built and tried", needs["publish"] == before and before >= {"build", "mac", "homebrew", "sign-in"}, f"{before} {needs}")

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

# The scripts, in a folder of their own and with programs that only write down what they were asked for.
place = os.path.join(WORK, "place")
fakes = os.path.join(WORK, "fakes")
os.makedirs(os.path.join(place, "tools"))
os.makedirs(fakes)
for file in ("tools/build_cui.sh", "tools/try_homebrew.sh", "tools/homebrew.py", "README.md", "LICENSE", "THIRD-PARTY.md"):
    shutil.copy(os.path.join(ROOT, file), os.path.join(place, file))
for name, text in {
    "dotnet": """while [ $# -gt 0 ]; do case $1 in -o) out=$2 ;; -p:Version=*) version=${1#*=} ;; esac; shift; done
mkdir -p "$out"
printf '#!/bin/sh\\n[ -z "$BROKEN" ] || exit 1\\ncase $1 in --version) echo %s ;; *) echo works ;; esac\\n' "${SAYS:-$version}" > "$out/cui"
chmod +x "$out/cui" && cp "$out/cui" "$out/cui.exe" && touch "$out/cui.pdb" "$out/cui.dbg\"""",
    "7z": f"""shift 2; exec {sys.executable} -m zipfile -c "$@\"""",
    "brew": f"""echo "$@" >> "{WORK}/brew.txt"
case $1 in --repository) echo "{WORK}/tap" ;; --prefix) echo "{WORK}/prefix" ;; esac""",
}.items():
    with open(os.path.join(fakes, name), "w", encoding="utf-8") as file:
        file.write("#!/bin/sh\n" + text + "\n")
    os.chmod(file.name, 0o755)


def script(name, *arguments, **more):
    done = subprocess.run([os.path.join(place, "tools", name), *arguments], capture_output=True, text=True, encoding="utf-8", stdin=subprocess.DEVNULL,
                          env={**os.environ, "PATH": fakes + os.pathsep + os.environ["PATH"], **more})
    return done.returncode, done.stdout + done.stderr


artifacts = os.path.join(place, "artifacts")
for rid, file in zip(built, packed):
    code, said = script("build_cui.sh", rid, "1.2.3", BROKEN="yes")
    path = os.path.join(artifacts, file)
    check(f"{rid}: is built and packed, and does not run on another system", code == 0 and os.path.exists(path), said)
    names = zipfile.ZipFile(path).namelist() if file.endswith("zip") else tarfile.open(path).getnames()
    check(f"{rid}: the program and what has to be read, nothing else", sorted(names) == sorted(["cui.exe" if "win" in rid else "cui", "README.md", "LICENSE", "THIRD-PARTY.md"]), names)
    check(f"{rid}: Linux and macOS can start it", "win" in rid or tarfile.open(path).getmember("cui").mode & 0o111 == 0o111)
check("no other files", sorted(os.listdir(artifacts)) == sorted([*packed, "native"]), os.listdir(artifacts))
shutil.rmtree(artifacts)
code, said = script("build_cui.sh", "osx-arm64", "1.2.3", "--try")
check("the program is tried", code == 0 and said.count("works") == 2, said)
shutil.rmtree(artifacts)
for name, more in (("a program that does not work", {"BROKEN": "yes"}), ("a program with another version", {"SAYS": "1.2.4"})):
    code, said = script("build_cui.sh", "osx-arm64", "1.2.3", "--try", **more)
    check(f"{name} is not packed", code != 0 and os.listdir(artifacts) == ["native"], f"{code} {said}")

files = os.path.join(WORK, "files")
os.makedirs(os.path.join(WORK, "prefix", "bin"))
os.makedirs(files)
for file in packed:
    with open(os.path.join(files, file), "w", encoding="utf-8") as out:
        out.write(file)
for version, good in (("1.2.3", True), ("1.2.4", False)):
    with open(os.path.join(WORK, "prefix", "bin", "cui"), "w", encoding="utf-8") as out:
        out.write("#!/bin/sh\necho 1.2.3\n")
    os.chmod(out.name, 0o755)
    open(os.path.join(WORK, "brew.txt"), "w", encoding="utf-8").close()
    code, said = script("try_homebrew.sh", version, files)
    with open(os.path.join(WORK, "brew.txt"), encoding="utf-8") as file:
        asked = [line.split()[0] for line in file if not line.startswith("--")]
    if good:
        check("Homebrew installs the formula, tries it and looks at its style", code == 0 and asked == ["tap-new", "install", "test", "style"], f"{code} {asked}\n{said}")
        with open(os.path.join(WORK, "tap", "Formula", "cui.rb"), encoding="utf-8") as file:
            text = file.read()
        check("it takes the files of the folder", text.count(f'url "file://{os.path.realpath(files)}/cui-') + text.count(f'url "file://{files}/cui-') >= 4, text)
    else:
        check("another version than the wanted one stops the release", code != 0 and "installed version 1.2.3 and not 1.2.4" in said, f"{code} {said}")

check("the documents name the right command", "brew install consolette/tap/cui" in read("docs", "SHELLS.md"))

shutil.rmtree(WORK)
print(f"homebrew_check: {count} checks, {len(failures)} FAILED")
sys.exit(1 if failures else 0)
