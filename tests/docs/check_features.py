#!/usr/bin/env python3
"""Compiles and runs every line in the middle column of docs/FEATURES.md.

usage: python3 tests/docs/check_features.py [--show]

The first C# block of a page has the names that all its lines use, a block with a class stands beside them. Every line
runs alone, in a terminal in memory and without keys: a line that asks something or waits for a key passes when it
gets that far. A line passes when it compiles, ends without another error and does not print a type name.
Commands for a shell (they start with one of SHELL) are not run. Needs a finished Release build of the library.
"""
import os, re, shutil, struct, subprocess, sys, tempfile, zlib

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
PAGES = [os.path.join(ROOT, "docs", "FEATURES.md")]
LIBRARY = os.path.join(ROOT, "src", "Consolette", "bin", "Release", "net10.0", "Consolette.dll")
SHELL = ("shop ", "cui ", "echo ", "CI=", "NO_COLOR=", "dotnet ")
STATES = re.compile(r"(yes|partly|no)\b|\.NET 10 only")


def read_page(path, has_state):
    """Returns (setup, classes, [(line number, what, code)], problems)."""
    source = open(path, encoding="utf-8").read()
    blocks = re.findall(r"```csharp\n(.*?)```", source, re.S)
    rows, problems, seen = [], [], {}
    lines = source.split("\n")
    for number, line in enumerate(lines, 1):
        if not line.startswith("| ") or lines[number].startswith("|--"):  # the line below a head
            continue
        cells = [c.strip() for c in re.split(r"(?<!\\)\|", line)[1:-1]]
        if len(cells) != 3:
            problems.append(f"line {number}: {len(cells)} cells and not 3")
            continue
        what, how, state = cells
        if has_state and not STATES.match(state):
            problems.append(f"line {number}: the state is not yes, partly or no: {state}")
        if state in ("no", "partly") and how != "–":
            problems.append(f"line {number}: no reason for '{state}'")
        if how == "–":
            continue
        code = how.strip("`").strip().replace("\\|", "|")
        if code in seen:
            problems.append(f"line {number}: the same code as line {seen[code]}")
        seen[code] = number
        if not code.startswith(SHELL):
            rows.append((number, what, code))
    return blocks[0], blocks[1:], rows, problems


def logo():
    """A small picture for the line that loads one."""
    def part(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))
    rows = b"".join(b"\0" + b"".join(bytes((x * 30, y * 30, 120)) for x in range(8)) for y in range(8))
    return (b"\x89PNG\r\n\x1a\n" + part(b"IHDR", struct.pack(">IIBBBBB", 8, 8, 8, 2, 0, 0, 0))
            + part(b"IDAT", zlib.compress(rows)) + part(b"IEND", b""))


PROGRAM = """
using Consolette;
foreach (var (number, line) in Lines.All)
{
    Console.Out.Write($"\\n@@@{number}\\n");
    UiTheme theme = UI.Theme; UiOutput output = UI.Output; bool tab = UI.TabProgress;
    TextWriter console = Console.Out;
    try
    {
        Console.Out.Write(UI.Test(() => line().GetAwaiter().GetResult()).Text);
    }
    catch (InvalidOperationException e) when (e.Message.StartsWith("The program waits for a key"))
    {
        Console.Out.Write(e.Message);
    }
    catch (Exception e)
    {
        Console.Out.Write("@@!" + e.GetType().Name + ": " + e.Message);
    }
    Console.SetOut(console);
    (UI.Theme, UI.Output, UI.TabProgress, UI.Language) = (theme, output, tab, "en");
}
"""


def main():
    if not os.path.exists(LIBRARY):
        sys.exit("check_features: build the solution first (dotnet build Consolette.slnx -c Release)")
    problems = []
    for page in PAGES:
        rows, found = check(page, has_state=page == PAGES[0])
        problems += found
        for problem in found:
            print(f"FAIL {os.path.basename(page)} {problem}")
        print(f"check_features: {os.path.basename(page)}: {rows} lines of code, {len(found)} problems")
    sys.exit(1 if problems else 0)


def check(page, has_state):
    """Runs the lines of one page. Returns (how many, problems)."""
    setup, classes, rows, problems = read_page(page, has_state)
    work = os.path.realpath(tempfile.mkdtemp(prefix="consolette-features-"))
    try:
        with open(os.path.join(work, "features.csproj"), "w") as f:
            f.write(f"""<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType>
<TargetFramework>net10.0</TargetFramework><Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings>
<NoWarn>CS1998;CS0219;CS0168;CS0642</NoWarn></PropertyGroup><ItemGroup>
<Reference Include="Consolette"><HintPath>{LIBRARY}</HintPath></Reference></ItemGroup></Project>""")
        if os.path.exists(os.path.join(ROOT, "global.json")):
            shutil.copy(os.path.join(ROOT, "global.json"), work)
        with open(os.path.join(work, "logo.png"), "wb") as f:
            f.write(logo())
        shutil.copy(os.path.join(ROOT, "samples", "Consolette.Showcase", "Catalog", "boat.gif"), work)
        with open(os.path.join(work, "Program.cs"), "w", encoding="utf-8") as f:
            f.write(PROGRAM)
        usings = [l for l in setup.split("\n") if l.startswith("using ")]
        names = "\n".join(l for l in setup.split("\n") if not l.startswith("using "))
        with open(os.path.join(work, "Lines.cs"), "w", encoding="utf-8") as f:
            f.write("\n".join(usings) + "\npublic static class Lines {\n")
            f.write("public static readonly (int, Func<Task>)[] All = [" + ", ".join(f"({n}, L{n})" for n, _, _ in rows) + "];\n")
            for number, _, code in rows:
                f.write(f"static async Task L{number}() {{\n#line hidden\n{names}\n#line {number} \"FEATURES.md\"\n{code};\n#line default\n}}\n")
            f.write("}\n" + "\n".join(classes))
        built = subprocess.run(["dotnet", "build", work, "-c", "Release", "-v", "q", "--nologo"], capture_output=True, text=True, timeout=300)
        if built.returncode != 0:
            errors = dict.fromkeys(re.findall(r"FEATURES\.md\((\d+),\d+\): error (.*?)(?: \[|$)", built.stdout, re.M))
            for number, message in errors:
                print(f"FAIL {os.path.basename(page)} line {number}: {message}")
            sys.exit("check_features: does not compile" if errors else built.stdout[-3000:])
        try:
            out = subprocess.run(["dotnet", os.path.join(work, "bin", "Release", "net10.0", "features.dll")], cwd=work,
                                 stdin=subprocess.DEVNULL, capture_output=True, timeout=60).stdout.decode("utf-8", "replace")
        except subprocess.TimeoutExpired as e:
            out = (e.stdout or b"").decode("utf-8", "replace")
            problems.append(f"line {re.findall(r'@@@(\d+)', out)[-1]}: does not end")
        shown = {int(n): body for n, body in re.findall(r"@@@(\d+)\r?\n(.*?)(?=\n@@@\d+|\Z)", out, re.S)}
        for number, what, code in rows:
            body = shown.get(number)
            if "--show" in sys.argv:
                print(f"--- {number} {what}\n    {code}\n{body}")
            if body is None:
                problems.append(f"line {number}: was not run")
            elif "@@!" in body:
                problems.append(f"line {number}: {body.split('@@!')[1].strip()[:200]}")
            elif re.search(r"\b(Consolette|System)\.[A-Z]\w+", body):
                problems.append(f"line {number}: prints a type name")
        return len(rows), problems
    finally:
        shutil.rmtree(work, ignore_errors=True)


if __name__ == "__main__":
    main()
