#!/usr/bin/env python3
"""Compiles and runs the code of everything that a user can try out, and compares the pictures.

usage: python3 tests/docs/check_play.py [--keep]

The showcase app has knobs for every component. The code beside them must be the code of the picture. So this takes the code of
every component with the values of the start, with every knob alone at another value, and with all knobs changed together. All of
it must compile exactly as shown, and it must print the picture that the showcase app shows, with the same colors. A question is compared at its first
picture and after the key "down". Something that moves is compared at its end.
Needs a finished Release build. Runs in under a minute.
"""
import html, json, os, re, shutil, subprocess, sys, tempfile

if __name__ == "__main__":
    sys.argv.insert(1, ".")  # check_code reads the folder of the site when it is loaded
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True
from check_code import LIBRARY, ROOT, split_types  # noqa: E402

SHOWCASE = os.path.join(ROOT, "samples", "Consolette.Showcase", "bin", "Release", "net10.0", "Consolette.Showcase.dll")

# Time in the code is real. Here it is the clock of the terminal in memory, so nobody waits.
CLOCK = """static class Thread { public static void Sleep(int time) => Check.Screen.Wait(time / 1000.0); }
static class Task { public static System.Threading.Tasks.Task CompletedTask => System.Threading.Tasks.Task.CompletedTask;
    public static System.Threading.Tasks.Task Delay(int time) { Check.Screen.Wait(time / 1000.0); return CompletedTask; } }"""

HARNESS = """using Consolette;
static class Check
{
    public static MemoryScreen Screen = new(80, 14);
    static readonly System.Text.Json.Utf8JsonWriter Json = new(Console.OpenStandardOutput());
    public static void Main() { Json.WriteStartArray(); All.Run(); Json.WriteEndArray(); Json.Flush(); }

    public static void Run(int number, bool moves, bool keys, Action code)
    {
        string first = "", second = "", error = "";
        try
        {
            if (moves) { Screen = new(80, 14); Screen.Run(code); first = Screen.Picture().ToHtml(80); }
            else if (!keys) first = UI.Record(code, 80).ToHtml(80);
            else
            {
                Recording? one = null, two = null, all = null;
                try { all = UI.Test(code, k => k.Look(w => one = w).Down().Look(w => two = w), 80, 24); }
                catch (Exception e) when (one is not null && e is InvalidOperationException) { }
                first = (one ?? all)!.ToHtml(80);
                second = (two ?? all)?.ToHtml(80) ?? "";
            }
        }
        catch (Exception e) { error = e.GetType().Name + ": " + e.Message; }
        UI.Language = "en";
        Json.WriteStartObject(); Json.WriteNumber("number", number); Json.WriteString("first", first);
        Json.WriteString("second", second); Json.WriteString("error", error); Json.WriteEndObject();
    }
}"""


def shown(picture):
    """The words and signs of a picture, for a person."""
    return html.unescape(re.sub(r"<[^>]+>", "", picture))


def write(work, plays, left):
    with open(os.path.join(work, "Program.cs"), "w", encoding="utf-8") as f:
        flag = lambda value: "true" if value else "false"
        f.write(HARNESS + "\nstatic class All { public static void Run() {\n" + "".join(
            f"Check.Run({k}, {flag(plays[k]['moves'])}, {flag(plays[k]['keys'])}, Play{k}.Code.Run);\n" for k in left) + "} }\n")


def compile_all(work, plays, fail):
    """Writes one file for every code. What does not compile is taken out, so that it does not hide the others."""
    left = []
    for k, play in enumerate(plays):
        body, types = split_types(play["code"].split("\n"))
        with open(os.path.join(work, f"P{k}.cs"), "w", encoding="utf-8") as f:
            f.write(f"using Consolette;\nnamespace Play{k};\n{CLOCK if play['moves'] else ''}\nstatic class Code {{ public static void Run() {{\n"
                    f"#line 1 \"play-{k}\"\n" + "\n".join(body) + "\n#line default\n} }\n" + "\n".join(types) + "\n")
        left.append(k)
    for _ in range(3):
        write(work, plays, left)
        r = subprocess.run(["dotnet", "build", work, "-c", "Release", "-v", "q", "--nologo"], capture_output=True, text=True, timeout=300)
        if r.returncode == 0:
            return left
        errors = {}
        for k, line, message in re.findall(r"play-(\d+)\((\d+),\d+\): error (.*?)(?: \[|$)", r.stdout, re.M):
            errors.setdefault(int(k), f"does not compile, line {line}: {message}\n{plays[int(k)]['code']}")
        if not errors:
            sys.exit(r.stdout[-3000:] + "\ncheck_play: the test project does not build")
        for k, why in errors.items():
            fail(k, why)
            os.unlink(os.path.join(work, f"P{k}.cs"))
            left.remove(k)
    sys.exit("check_play: still compile errors after 3 rounds")


def main():
    if not os.path.exists(SHOWCASE):
        sys.exit("check_play: build the solution first (dotnet build Consolette.slnx -c Release)")
    work, failures = os.path.realpath(tempfile.mkdtemp(prefix="consolette-play-")), []
    listed = os.path.join(work, "plays.json")
    # With an editor a text with several lines has one more key, and that key does nothing in the showcase app.
    env = {name: value for name, value in os.environ.items() if name not in ("EDITOR", "VISUAL")}
    subprocess.run(["dotnet", SHOWCASE, "--plays", listed], check=True, timeout=60, env=env)
    plays = json.load(open(listed, encoding="utf-8"))

    def fail(k, why):
        failures.append(f"{plays[k]['component']} / {plays[k]['variant']}: {why}")

    with open(os.path.join(work, "play.csproj"), "w") as f:
        f.write(f"""<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType>
<TargetFramework>net10.0</TargetFramework><Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings>
<NoWarn>CS0219;CS0168;CS0436;CS1998</NoWarn></PropertyGroup><ItemGroup>
<Reference Include="Consolette"><HintPath>{LIBRARY}</HintPath></Reference></ItemGroup></Project>""")
    if os.path.exists(os.path.join(ROOT, "global.json")):
        shutil.copy(os.path.join(ROOT, "global.json"), work)

    left = compile_all(work, plays, fail)
    out = subprocess.run(["dotnet", os.path.join(work, "bin", "Release", "net10.0", "play.dll")], stdin=subprocess.DEVNULL,
                         capture_output=True, timeout=60, env=env)
    if out.returncode:
        sys.exit(out.stderr.decode("utf-8", "replace")[-3000:] + "\ncheck_play: the test program has stopped")
    for result in json.loads(out.stdout):
        k = result["number"]
        play = plays[k]
        if play["problem"]:  # these values do not go together: the code must say the same as the page
            if play["problem"] not in result["error"]:
                fail(k, f"the page says '{play['problem']}', the code says '{result['error']}'")
        elif result["error"]:
            fail(k, "throws " + result["error"])
        elif play["picture"] != result["first"]:
            fail(k, f"the code gives another picture:\n{shown(result['first'])}\nthe page shows:\n{shown(play['picture'])}\n{play['code']}")
        elif play["keys"] and result["second"] and play["afterDown"] != result["second"]:
            fail(k, f"another picture after the key down:\n{shown(result['second'])}\nthe page shows:\n{shown(play['afterDown'])}")

    if "--keep" in sys.argv:
        print(f"kept in {work}")
    else:
        shutil.rmtree(work, ignore_errors=True)
    if failures:
        print("\n".join(failures))
    print(f"check_play: {len(plays)} codes of {len({play['component'] for play in plays})} components, {len(left)} run, {len(failures)} wrong")
    sys.exit(1 if failures else 0)


if __name__ == "__main__":
    main()
