#!/usr/bin/env python3
"""Makes the packages like a release does, looks into them, and installs them into new projects like a user does.

usage: python3 tests/package/package_check.py              makes the packages first
       python3 tests/package/package_check.py <folder>     looks at the packages in a folder, for example before they are published

Nothing is published. The new project takes the two packages only from the folder, never from the web, and keeps them in a
folder of its own, so nothing stays on the computer. The packages of others come from the ones that are here already.
"""
import glob, os, re, shutil, struct, subprocess, sys, tempfile, zipfile
import xml.etree.ElementTree as xml

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
NAMES = ("Consolette", "Consolette.Logging")
PICTURES = ("https://raw.githubusercontent.com/", "https://img.shields.io/")  # nuget.org shows pictures from few addresses
failures, count = [], 0


def check(name, good, more=""):
    global count
    count += 1
    if not good:
        failures.append(name)
        print(f"[FAIL] {name}\n{more}")


def dotnet(*command, cwd, env=None, keys=""):
    done = subprocess.run(["dotnet", *command], cwd=cwd, env={**os.environ, **(env or {})}, input=keys, capture_output=True, text=True, encoding="utf-8", timeout=600)
    return done.returncode, done.stdout + done.stderr


def make(folder):
    for name in NAMES:
        # In a place of its own: other tests use the files in bin at the same time.
        code, said = dotnet("pack", os.path.join("src", name), "-c", "Release", "-o", folder, "--artifacts-path", folder + "-parts", "-p:Version=0.0.1-check", "-v", "q", "--nologo", cwd=ROOT)
        check(f"{name}: dotnet pack", code == 0, said[-2000:])


def look(folder, name):
    """Looks into one package and returns its version."""
    found = [f for f in glob.glob(os.path.join(folder, name + ".*.nupkg")) if re.fullmatch(re.escape(name) + r"\.\d.*\.nupkg", os.path.basename(f))]
    check(f"{name}: one package", len(found) == 1, str(found))
    if len(found) != 1:
        return None
    with zipfile.ZipFile(found[0]) as package:
        files, text = package.namelist(), package.read(name + ".nuspec").decode("utf-8-sig")
        page, icon = (package.read(f) if f in files else b"" for f in ("PACKAGE.md", "icon.png"))
    facts = xml.fromstring(re.sub(r' xmlns="[^"]+"', "", text)).find("metadata")
    fact = lambda key: (facts.findtext(key) or "").strip()

    check(f"{name}: its files", {f"lib/net10.0/{name}.dll", f"lib/net10.0/{name}.xml", "PACKAGE.md", "icon.png", "THIRD-PARTY.md"} <= set(files), str(files))
    check(f"{name}: nothing else", all(re.match(r"lib/net10\.0/|_rels/|package/|\[Content_Types\]|PACKAGE\.md|icon\.png|THIRD-PARTY\.md|" + re.escape(name) + r"\.nuspec", f) for f in files), str(files))
    check(f"{name}: the facts", fact("id") == name and fact("license") == "MIT" and fact("readme") == "PACKAGE.md" and fact("icon") == "icon.png"
          and fact("projectUrl").startswith("https://") and 40 < len(fact("description")) < 4000 and len(fact("tags").split()) > 3, text)
    repository = facts.find("repository")
    if os.path.exists(os.path.join(ROOT, ".git")):  # the copy of tools/check.sh has none
        check(f"{name}: the commit it was made from", repository is not None and re.fullmatch("[0-9a-f]{40}", repository.get("commit", "")), text)
    needs = {d.get("id"): d.get("version") for d in facts.iter("dependency")}
    wanted = {} if name == NAMES[0] else {NAMES[0]: fact("version"), "Microsoft.Extensions.Logging.Abstractions": "10.0.0"}
    check(f"{name}: what it needs", needs == wanted, str(needs))
    check(f"{name}: the icon is a square picture", icon[:8] == b"\x89PNG\r\n\x1a\n" and len({*struct.unpack(">II", icon[16:24])}) == 1 and 128 <= struct.unpack(">I", icon[16:20])[0] <= 512 and len(icon) < 1 << 20)
    page = page.decode("utf-8")
    links, pictures = re.findall(r"(?<!!)\[[^\]]*\]\(([^)]+)\)", page), re.findall(r"!\[[^\]]*\]\(([^)]+)\)", page)
    check(f"{name}: the page has only whole addresses", links and all(l.startswith("https://") for l in links), str(links))
    check(f"{name}: the pictures of the page are shown on nuget.org", all(p.startswith(PICTURES) for p in pictures), str(pictures))
    for picture in pictures:
        file = re.sub(r"^https://raw\.githubusercontent\.com/[^/]+/[^/]+/main/", "", picture)
        check(f"{name}: {file} exists", os.path.isfile(os.path.join(ROOT, file)))
    check(f"{name}: the page says how to install it", f"dotnet add package {name}\n" in page, page)

    symbols = found[0][:-len("nupkg")] + "snupkg"
    check(f"{name}: the symbols for the debugger", os.path.isfile(symbols) and f"lib/net10.0/{name}.pdb" in zipfile.ZipFile(symbols).namelist())
    return fact("version")


def install(folder, version, work):
    """A new project, like somebody who has read the page of the package."""
    shutil.copy(os.path.join(ROOT, "global.json"), work)
    here = os.path.expanduser(os.environ.get("NUGET_PACKAGES") or "~/.nuget/packages")
    known = f'<fallbackPackageFolders><add key="known" value="{here}" /></fallbackPackageFolders>' if os.path.isdir(here) else ""
    own = "".join(f'<package pattern="{name}" />' for name in NAMES)
    with open(os.path.join(work, "nuget.config"), "w") as file:
        file.write(f'<configuration><packageSources><clear /><add key="here" value="{folder}" /><add key="web" value="https://api.nuget.org/v3/index.json" /></packageSources>'
                   f'<packageSourceMapping><packageSource key="here">{own}</packageSource><packageSource key="web"><package pattern="*" /></packageSource></packageSourceMapping>{known}</configuration>')
    app, env = os.path.join(work, "app"), {"NUGET_PACKAGES": os.path.join(work, "packages")}
    code, said = dotnet("new", "console", "-o", app, "--no-restore", cwd=work, env=env)
    check("dotnet new console", code == 0, said)
    for name in reversed(NAMES):  # the second one is there already then, as a part of the first one
        code, said = dotnet("add", app, "package", name, "--version", version, cwd=work, env=env)
        check(f"dotnet add package {name}", code == 0, said[-2000:])
    page = open(os.path.join(ROOT, "src", NAMES[0], "PACKAGE.md"), encoding="utf-8").read()
    code = re.search(r"```csharp\n(.*?)```", page, re.S)[1]
    with open(os.path.join(app, "Program.cs"), "w", encoding="utf-8") as file:
        file.write(code.replace("using Consolette;", "using Consolette;\nusing Microsoft.Extensions.Logging;") + """
UI.Ok($"Hello {name}, version {LibraryInfo.Version}");
AddLogging(null);

static void AddLogging(ILoggingBuilder? logging) => logging?.AddConsolette();
""")
    code, said = dotnet("build", app, "-c", "Release", "-v", "q", "--nologo", "-warnaserror", cwd=work, env=env)
    check("the program of the page builds without a warning", code == 0, said[-2000:])
    if code == 0:
        code, said = dotnet(os.path.join(app, "bin", "Release", "net10.0", "app.dll"), cwd=work, keys="Ann\n")
        check("the program of the page runs", code == 0 and "worker" in said and "12 files copied" in said, said)
        check("the library knows its version", f"Hello Ann, version {version}" in said, said)


def main():
    work = os.path.realpath(tempfile.mkdtemp(prefix="consolette-package-"))
    try:
        folder = os.path.abspath(sys.argv[1]) if len(sys.argv) > 1 else os.path.join(work, "made")
        if len(sys.argv) < 2:
            make(folder)
        versions = {look(folder, name) for name in NAMES}
        check("both packages have the same version", len(versions) == 1 and None not in versions, str(versions))
        if not failures:
            install(folder, versions.pop(), work)
    finally:
        shutil.rmtree(work, ignore_errors=True)
    print(f"package_check: {count} checks, {len(failures)} FAILED")
    sys.exit(1 if failures else 0)


main()
