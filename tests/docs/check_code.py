#!/usr/bin/env python3
"""Compiles and runs everything a reader can copy: the C# examples of README.md, docs/GUIDE.md, docs/EXTENDING.md and
docs/MIGRATION.md, of the getting started page, of the list for an AI and under every picture of the website, the lines for a shell, and the dashboards.

usage: python3 tests/docs/check_code.py <site dir> [--keep]

A snippet passes when
  1. it is code a user would write: no ScreenBuffer rendering, no private method, no marker;
  2. it compiles exactly as shown;
  3. it prints something, and not just a type name such as "Consolette.Table";
  4. no other example on the same page shows the same code;
  5. it prints the same words as the picture above it, so the picture is what a reader gets;
  6. a ```text block below it in one of these files is exactly what it prints.

The lists of options show the examples in the comments of the library. They use names of the program around them, so
they are only compiled, together with stand_ins.cs.

README.md, GUIDE.md, EXTENDING.md, MIGRATION.md, llms.txt and getting-started.html must stand on their own: a block may use the `using` lines
of earlier blocks in the same file, nothing else. The component pages may use the public
members of samples/Consolette.Showcase/Catalog/SampleData.cs (public static class SampleData)
and every Consolette namespace.
A line for a shell (data-shell) runs in bash with the real command cui, and it must print the picture beside it. There
"df" and "git" print the texts of ShellLines.cs. The dashboards and the programs to copy are whole programs, so
check_dashboards.py and check_programs.py use them in a terminal, at the same time.
Needs a finished Release build. Snippets that wait for a key, that move or that print the time of now are compiled
but not run.
"""
import glob, html, os, re, shutil, subprocess, sys, tempfile, textwrap

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SITE = os.path.abspath(sys.argv[1])
SAMPLE = os.path.join(ROOT, "samples", "Consolette.Showcase", "Catalog", "SampleData.cs")
SHELL_LINES = os.path.join(ROOT, "samples", "Consolette.Showcase", "Catalog", "Site", "ShellLines.cs")
CUI = os.path.join(ROOT, "src", "Consolette.Cli", "bin", "Release", "net10.0")
LIBRARY = os.path.join(ROOT, "src", "Consolette", "bin", "Release", "net10.0", "Consolette.dll")
NOT_RUN = re.compile(r"\bUI\.(Ask|Arrange|Select|Search|Confirm|Pick|Slide|Toggle|Rate|Dialog|Palette|Guide|Fill|WaitForKey)|\.(Ask|AskAsync|TryAsk)\(|\.Start\((?!new )|ReadKey|ConsoleInputReader|\bUI\.(Progress|Status|Track|Time|Countdown)\(|\.Down\(TimeSpan|\.TrackRead\(|\.Run(Async)?\(|\bUI\.Log\.|\bUI\.(Terminal|Copy|Notify)\b|\bPicture\.Load\(|\bUI\.(Together|Download|Browse|Pager|Serve)|\bIAsyncEnumerable\b|\.Browse\(|\bnew Pager\(|\bkeys => keys\b|\bUI\.CatchErrors\(")
PAGES = {"README.md": "README.md", **{name: os.path.join("docs", name) for name in ("GUIDE.md", "EXTENDING.md", "MIGRATION.md")}}
INTERNAL = re.compile(r"ScreenBuffer|\bprivate\b|</?example:|\.Render\(")
TYPE_DECL = re.compile(r"^(public |internal )?(sealed |static |readonly )*(record|class|struct|enum|interface)\b")
USING = re.compile(r"^using (static )?[\w.]+;\s*$")


def text(fragment):
    return html.unescape(re.sub(r"<[^>]+>", "", fragment))


def collect():
    """Yields (page, name, code, stands_alone, pictures). For the pages in Markdown the picture is the exact output."""
    for page, path in PAGES.items():
        source = open(os.path.join(ROOT, path), encoding="utf-8").read()
        for i, (code, output, shown) in enumerate(re.findall(r"```csharp\n(.*?)```(\s*```text\n(.*?)```)?", source, re.S), 1):
            yield page, f"block {i}", code, True, [shown] if output else []
    for i, code in enumerate(re.findall(r"```csharp\n(.*?)```", open(os.path.join(SITE, "llms.txt"), encoding="utf-8").read(), re.S), 1):
        yield "llms.txt", f"block {i}", code, True, []
    for path in sorted(glob.glob(os.path.join(SITE, "*.html"))):
        page, source = os.path.basename(path), open(path, encoding="utf-8").read()
        if page == "getting-started.html":
            # A block is every pre that is not a picture. The pictures between it and the next block belong to it.
            # What has a language is no C#: lines for a shell, and text for a file.
            parts = re.split(r'<pre(?! class="term")(?![^>]* data-language=)[^>]*>(.*?)</pre>', source, flags=re.S)
            for i in range(1, len(parts), 2):
                yield page, f"block {i // 2 + 1}", text(parts[i]), True, pictures_of(parts[i + 1])
            continue
        for part in re.split(r'(?=<div class="example[" ])', source)[1:]:
            if is_for_a_shell(part):
                continue
            part = part.split('<a class="thumb"')[0]  # small pictures after the last example belong to other pages
            name = re.search(r'<span class="name">(.*?)</span>', part, re.S)
            code = re.search(r'<details class="code".*?<pre[^>]*>(.*?)</pre>', part, re.S)
            pictures = pictures_of(part)
            if code:
                yield page, text(name.group(1)) if name else "?", text(code.group(1)), False, pictures
            elif page != "components.html":
                yield page, text(name.group(1)) if name else "?", "", False, pictures


def comments():
    """Yields (page, address, code) for every example in a comment of the library. What several pages show counts once."""
    seen = set()
    for path in sorted(glob.glob(os.path.join(SITE, "*.html"))):
        page, source = os.path.basename(path), open(path, encoding="utf-8").read()
        for part in re.split(r'(?=<(?:section|details|div)[^>]* id="(?:type|option|shared)-)', source)[1:]:
            for code in re.findall(r'<pre class="source"(?![^>]* data-language=)[^>]*>(.*?)</pre>', part.split('<div class="example')[0], re.S):
                if code not in seen:
                    seen.add(code)
                    yield page, re.search(r'id="([^"]+)"', part).group(1), text(code)


def is_for_a_shell(part):
    return "data-shell" in part.split(">", 1)[0]


def shell_lines():
    """Runs every line for a shell. Returns how many there are, and what is wrong with them."""
    source, wrong, number = open(os.path.join(SITE, "index.html"), encoding="utf-8").read(), [], 0
    with tempfile.TemporaryDirectory(prefix="consolette-shell-") as work:
        # Every computer has other disks and files, so these two commands say here what stands in the file.
        for name, said in re.findall(r'public const string (\w+) = """\n(.*?)\n *""";', open(SHELL_LINES, encoding="utf-8").read(), re.S):
            command = os.path.join(work, name.lower())
            with open(command, "w", encoding="utf-8") as f:
                f.write(f"#!/bin/sh\ncat <<'END'\n{textwrap.dedent(said)}\nEND\n")
            os.chmod(command, 0o755)
        env = dict(os.environ, PATH=os.pathsep.join([work, CUI, os.environ["PATH"]]), COLUMNS="58", LC_ALL="en_US.UTF-8")
        for part in filter(is_for_a_shell, re.split(r'(?=<div class="example[" ])', source)):
            number += 1
            line = text(re.search(r"<code>(.*?)</code>", part, re.S).group(1))
            done = subprocess.run(["bash", "-c", "set -o pipefail; " + line], cwd=work, env=env, stdin=subprocess.DEVNULL, capture_output=True, timeout=60)
            printed, shown = ([row.rstrip() for row in t.strip("\n").split("\n")] for t in (done.stdout.decode("utf-8", "replace"), pictures_of(part)[0]))
            if done.returncode != 0 or printed != shown:
                wrong.append(f"index.html / {line}: exit code {done.returncode}, and it does not print the picture beside it but:\n" + "\n".join(printed) + "\n" + done.stderr.decode("utf-8", "replace"))
    return number, wrong


def pictures_of(part):
    """The text of every frame of the example, in the first theme that is shown."""
    found = re.findall(r'<div class="theme-combo" data-theme="([^"]*)"[^>]*>\s*<pre class="term"[^>]*>(.*?)</pre>', part, re.S)
    return [text(body) for theme, body in found if theme == found[0][0]]


def own_words_back(code):
    """Every example is a program of its own, so its words must not stand in the next one."""
    return "".join(f"Consolette.UI.Words[{word}] = null;\n" for word in sorted(set(re.findall(r'\bUI\.Words\[("[^"]+")\] = ', code))))


def words(shown):
    return set(re.findall(r"\w[\w.:/@%-]*\w|\w", shown))


def split_types(lines):
    """Type declarations at column 0 go beside the method, everything else inside it."""
    body, types, i = [], [], 0
    while i < len(lines):
        if TYPE_DECL.match(lines[i]):
            j = i
            while j < len(lines) and not (re.match(r"^\S.*;\s*$", lines[j]) or re.match(r"^}", lines[j])):
                j += 1
            types += lines[i:j + 1]
            body += [""] * (j + 1 - i)
            i = j + 1
        else:
            body.append(lines[i])
            i += 1
    return body, types


def main():
    if not os.path.exists(LIBRARY):
        sys.exit("check_code: build the solution first (dotnet build Consolette.slnx -c Release)")
    snippets, failures, seen, usings_of = list(collect()), [], {}, {}
    first_comment = len(snippets)  # only compiled, and it may use what is in stand_ins.cs
    snippets += [(page, name, code, False, []) for page, name, code in comments()]
    work = os.path.realpath(tempfile.mkdtemp(prefix="consolette-code-"))

    def fail(k, why):
        failures.append((k, f"{snippets[k][0]} / {snippets[k][1]}: {why}"))

    with open(os.path.join(work, "code.csproj"), "w") as f:
        f.write(f"""<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType>
<TargetFramework>net10.0</TargetFramework><Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings>
<NoWarn>CS1998;CS0219;CS0168;CS8321</NoWarn></PropertyGroup><ItemGroup>
<Reference Include="Consolette"><HintPath>{LIBRARY}</HintPath></Reference></ItemGroup></Project>""")
    if os.path.exists(os.path.join(ROOT, "global.json")):
        shutil.copy(os.path.join(ROOT, "global.json"), work)
    namespaces = set()
    for path in glob.glob(os.path.join(ROOT, "src", "Consolette", "**", "*.cs"), recursive=True):
        if os.sep + "obj" + os.sep not in path:
            namespaces |= set(re.findall(r"^namespace (Consolette[\w.]*);", open(path, encoding="utf-8").read(), re.M))
    sample = os.path.exists(SAMPLE)
    if sample:
        shutil.copy(SAMPLE, work)
    shutil.copy(os.path.join(ROOT, "tests", "docs", "stand_ins.cs"), work)

    calls, compiled = [], []
    for k, (page, name, code, alone, _) in enumerate(snippets):
        if not code.strip():
            fail(k, "no code")
            continue
        found = INTERNAL.search(code) if not alone and k < first_comment else re.search(r"</?example:", code)
        if found:
            fail(k, f"internal code, contains '{found.group(0)}'")
            continue
        if k < first_comment:
            if (page, code.strip()) in seen:
                fail(k, f"same code as '{seen[(page, code.strip())]}'")
            seen.setdefault((page, code.strip()), name)
        lines = code.rstrip().split("\n")
        own = [l for l in lines if USING.match(l)]
        lines = ["" if USING.match(l) else l for l in lines]
        if alone:
            usings_of.setdefault(page, []).extend(u for u in own if u not in usings_of.get(page, []))
            usings = list(usings_of[page])
        else:
            usings = sorted({f"using {n};" for n in namespaces} | set(own))
            if sample:
                found = re.search(r"^namespace ([\w.]+);", open(SAMPLE, encoding="utf-8").read(), re.M)
                usings += [f"using {found.group(1)};", f"using static {found.group(1)}.SampleData;"] if found else ["using static SampleData;"]
        body, types = split_types(lines)
        # A whole program has the words of its command line, and may end with an exit code.
        result = "Task<int>" if alone and re.search(r"^return\b(?!;)", code, re.M) else "Task"
        with open(os.path.join(work, f"S{k}.cs"), "w", encoding="utf-8") as f:
            f.write("\n".join(dict.fromkeys(usings)) + f"\nnamespace Snippet{k};\npublic class Snippet{' : StandIns' if k >= first_comment else ''} {{ public static async {result} Run(string[] args) {{\n"
                    f"#line 1 \"snippet-{k}\"\n" + "\n".join(body) + "\n#line default\n} }\n" + "\n".join(types) + "\n")
        compiled.append(k)
        # A question in UI.Test has its keys with it.
        if k < first_comment and (not NOT_RUN.search(code) or (page in PAGES and "UI.Test(" in code)):
            calls.append(k)

    def write_program():
        with open(os.path.join(work, "Program.cs"), "w") as f:
            f.write("".join(f'Console.Out.Write("\\n@@@{k}\\n"); Console.Out.Flush();\ntry {{ await Snippet{k}.Snippet.Run([]); }} '
                            f'catch (Exception e) {{ Console.Out.Write("\\n@@!" + e.GetType().Name + ": " + e.Message + "\\n"); }}\n'
                            # An example that sets the theme or the language must not change the ones after it.
                            'Consolette.UI.Theme = Consolette.UiThemes.Auto;\nConsolette.UI.Language = "en";\n' + own_words_back(snippets[k][2]) for k in calls) or "return;\n")

    # A snippet that does not compile must not hide the others: take it out and build again.
    for _ in range(3):
        write_program()
        r = subprocess.run(["dotnet", "build", work, "-c", "Release", "-v", "q", "--nologo"], capture_output=True, text=True, timeout=300)
        if r.returncode == 0:
            break
        errors = {}
        for k, line, message in re.findall(r"snippet-(\d+)\((\d+),\d+\): error (.*?)(?: \[|$)", r.stdout, re.M):
            errors.setdefault(int(k), f"line {line}: {message}")
        if not errors:
            print(r.stdout[-3000:])
            sys.exit("check_code: the test project does not build")
        for k, why in errors.items():
            fail(k, "does not compile, " + why)
            os.unlink(os.path.join(work, f"S{k}.cs"))
            compiled.remove(k)
            if k in calls:
                calls.remove(k)
    else:
        sys.exit("check_code: still compile errors after 3 rounds")

    try:
        out = subprocess.run(["dotnet", os.path.join(work, "bin", "Release", "net10.0", "code.dll")], stdin=subprocess.DEVNULL,
                             cwd=work, capture_output=True, timeout=60).stdout.decode("utf-8", "replace")
    except subprocess.TimeoutExpired as e:
        out = (e.stdout or b"").decode("utf-8", "replace")
        last = re.findall(r"@@@(\d+)", out)
        if last:
            fail(int(last[-1]), "does not end")
    results = {int(k): body for k, body in re.findall(r"@@@(\d+)\r?\n(.*?)(?=\n@@@\d+|\Z)", out, re.S)}
    for k in calls:
        body = re.sub(r"\x1b\[[0-9;?]*[a-zA-Z]", "", results.get(k, ""))
        if "@@!" in body:
            fail(k, "throws " + body.split("@@!")[1].strip()[:140])
        elif not body.strip():
            fail(k, "prints nothing")
        elif re.search(r"^\s*(Consolette|System)(\.\w+)+\s*$", body, re.M):
            fail(k, f"prints a type name instead of a result: {body.strip()[:60]}")
        elif snippets[k][0] in PAGES:
            shown, printed = ([line.rstrip() for line in t.strip("\n").split("\n")] for t in ((snippets[k][4] or [""])[0], body))
            if snippets[k][4] and shown != printed:
                fail(k, "the output below it is not what it prints:\n" + "\n".join(printed))
        elif snippets[k][4]:
            pictures = [words(p) for p in snippets[k][4]]
            printed, least = words(body), set.intersection(*pictures)
            missing, extra = sorted(least - printed), sorted(printed - set.union(*pictures))
            if missing or extra:
                fail(k, "the picture shows something else: " + "; ".join(
                    f"{what} {', '.join(found[:5])}" for what, found in (("not printed:", missing), ("not in the picture:", extra)) if found))

    lines, wrong = shell_lines()
    for line in [line for _, line in sorted(failures)] + wrong:
        print("[FAIL]", line)
    bad = len({k for k, _ in failures}) + len(wrong)
    print(f"check_code: {first_comment} snippets and {len(snippets) - first_comment} in comments, {len(compiled)} compiled, {len(calls)} run, {lines} lines for a shell, {bad} FAILED", flush=True)
    whole = [subprocess.Popen([sys.executable, os.path.join(ROOT, "tests", "docs", name), *words]) for name, *words in (("check_dashboards.py", SITE), ("check_programs.py",))]
    bad += sum(check.wait() != 0 for check in whole)
    if "--keep" in sys.argv:
        print("kept:", work)
    else:
        shutil.rmtree(work)
    sys.exit(1 if bad else 0)


if __name__ == "__main__":
    main()
