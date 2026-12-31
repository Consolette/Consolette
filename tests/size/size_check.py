#!/usr/bin/env python3
"""A native program carries only what it uses. Builds small programs and compares each of them with one that has no library.

usage: python3 tests/size/size_check.py     build the solution first (Release)

When one is too large, something new is always there: a static field that makes objects, LINQ or reflection in the core, or a
delegate that takes a pair, such as Array.Find over a list of (string, string), which brings the type loader of .NET. The sizes are
those of the file on the disk, the memory is what the whole process had at most.
"""
import concurrent.futures, os, platform, shutil, subprocess, sys, tempfile

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
LIBRARY = os.path.join(ROOT, "src", "Consolette", "bin", "Release", "net10.0", "Consolette.dll")
SMALL = '<ItemGroup><RuntimeHostConfigurationOption Include="Consolette.Reflection" Value="false" Trim="true" /></ItemGroup>'
TABLE = 'UI.Print(new Table("Name", "Load").Row("api", 41).Row("db", 77));'
PROGRAMS = {  # name: the program, more for the project file, how many KB it can have more than the empty one
    "empty": ('Console.WriteLine("Hello");', "", 0),
    "line": ('UI.Ok("Saved");', "", 700),
    "spinner": ('using (var work = UI.Status("Work")) work.Ok("Done");', "", 1150),
    "time": ('UI.Time("Work", () => { });', "", 1300),
    "table": (TABLE, "", 1400),
    "table_small": (TABLE, SMALL, 850),
    "grid": ('new DataGrid<string>(["api", "db"]).Browse();', "", 2700),
    "serve": ('await UI.Serve(() => UI.Ok("Saved"), server => server.Port(0), new CancellationTokenSource(500).Token);', "", 3900),
}
ROOM = 1 if platform.system() == "Darwin" else 1.1  # the limits are from a Mac, other systems have a little larger files
RID = {"Darwin": "osx", "Linux": "linux"}[platform.system()] + ("-arm64" if platform.machine() in ("arm64", "aarch64") else "-x64")


def build(work, name):
    code, more, _ = PROGRAMS[name]
    folder = os.path.join(work, name)
    os.makedirs(folder)
    with open(os.path.join(folder, name + ".csproj"), "w") as f:
        f.write('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>'
                '<Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings><PublishAot>true</PublishAot><InvariantGlobalization>true</InvariantGlobalization>'
                f'</PropertyGroup><ItemGroup><Reference Include="Consolette"><HintPath>{LIBRARY}</HintPath></Reference></ItemGroup>{more}</Project>')
    with open(os.path.join(folder, "Program.cs"), "w") as f:
        f.write(code if name == "empty" else "using Consolette;\n" + code)
    out = os.path.join(folder, "out")
    done = subprocess.run(["dotnet", "publish", folder, "-c", "Release", "-r", RID, "-o", out, "-v", "q", "--nologo"], capture_output=True, text=True, timeout=600)
    return (os.path.join(out, name), "") if done.returncode == 0 else (None, done.stdout[-1500:] + done.stderr[-500:])


def run(path):
    """The output and the memory of one run. A process of its own counts it, or the largest one of all would be the answer."""
    counter = ("import resource, subprocess, sys; done = subprocess.run(sys.argv[1:], capture_output=True); "
               "print(done.returncode, resource.getrusage(resource.RUSAGE_CHILDREN).ru_maxrss); sys.stdout.flush(); sys.stdout.buffer.write(done.stdout)")
    done = subprocess.run([sys.executable, "-c", counter, path], capture_output=True, text=True, encoding="utf-8")
    first, _, text = done.stdout.partition("\n")
    code, memory = first.split()
    return int(code), int(memory) / (1024 * 1024 if platform.system() == "Darwin" else 1024), text


def main():
    if not os.path.exists(LIBRARY):
        sys.exit("size_check: build the solution first (dotnet build Consolette.slnx -c Release)")
    work, failed = os.path.realpath(tempfile.mkdtemp(prefix="consolette-size-")), 0
    try:
        shutil.copy(os.path.join(ROOT, "global.json"), work)
        with concurrent.futures.ThreadPoolExecutor(2) as pool:
            built = dict(zip(PROGRAMS, pool.map(lambda name: build(work, name), PROGRAMS)))
        empty = os.path.getsize(built["empty"][0]) if built["empty"][0] else 0
        for name, (path, problem) in built.items():
            if not path:
                failed += 1
                print(f"FAIL {name} does not build\n{problem}")
                continue
            size, limit, (code, memory, text) = os.path.getsize(path), int(PROGRAMS[name][2] * ROOM), run(path)
            more = (size - empty) / 1024
            good = more <= limit and code == 0 and {"empty": "Hello", "line": "Saved", "spinner": "Done", "time": "Work", "serve": "http://127.0.0.1:"}.get(name, "api") in text
            failed += not good
            print(f"{'PASS' if good else 'FAIL'} {name:<12} {size / 1048576:5.2f} MB, {more:5.0f} KB more than an empty program (at most {limit}), {memory:4.1f} MB of memory" + ("" if good else f"\n     code {code}: {text[:300]}"))
    finally:
        shutil.rmtree(work, ignore_errors=True)
    print(f"size_check: {len(PROGRAMS)} programs, {failed} FAILED")
    sys.exit(1 if failed else 0)


if __name__ == "__main__":
    main()
