#!/usr/bin/env python3
"""An AI agent uses a program: it starts "shop mcp" and calls the commands as tools.

  python3 tests/terminal/agent_check.py     build the solution first (Release)

The server and every command are real programs here, also on Windows. On macOS and Linux the agent
sits in a terminal once more, because no command may ask or write there.
"""
import json, os, queue, shutil, signal, subprocess, sys, tempfile, threading, time

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
LIBRARY = os.path.join(ROOT, "src", "Consolette", "bin", "Release", "net10.0", "Consolette.dll")
WINDOWS = os.name == "nt"
LONGEST = 60  # seconds: on a busy computer a program starts slowly
WIDE = "Zoë \"東京\" Łódź 👩‍👩‍👧 ─│✓"
NEW = {"io.modelcontextprotocol/protocolVersion": "2026-07-28", "io.modelcontextprotocol/clientCapabilities": {}}

PROGRAM = r'''
using System.Diagnostics;
using System.Runtime.InteropServices;
using Consolette;

string folder = Environment.GetEnvironmentVariable("SHOP_FOLDER")!;
void Note(string name) => File.WriteAllText(Path.Combine(folder, name), Environment.ProcessId.ToString());

return await UI.App("shop", "Manages a small shop").Version("2.1").Json().Mcp()
    .Command("list", "Shows all items", c => c.ReadOnly().Do(() => UI.Table(["Name", "Free space"], [["Apples", 3], [Wide(), 12.5]])))
    .Command("say", "Writes a text", c => c.Argument<string>("text", "What").Option("times", "How often", 1).Do((text, times) => { for (int i = 0; i < times; i++) UI.Say(text); }))
    .Command("plain", "Writes it without the library", c => c.Argument<string>("text", "What").Do(text => Console.WriteLine(text)))
    .Command("close", "Closes the shop", c => c.ExitCode(3, "It is closed already").Do(() => { UI.Error("Nobody is here"); return 3; }))
    .Command("other", "Writes with another program", c => c.Do(() =>
    {
        var start = OperatingSystem.IsWindows() ? new ProcessStartInfo("cmd", ["/c", "echo from another program"]) : new ProcessStartInfo("sh", ["-c", "printf '\\033[31mfrom \\033[1manother\\033[0m program\\n'"]);
        using Process other = Process.Start(start)!;
        other.WaitForExit();
    }))
    .Command("ask", "Asks a person", c => c.Option<string?>("name", "Who it is", null).Do(name => UI.Say("Hello " + (name ?? UI.Ask("What is your name?")))))
    .Command("knock", "Writes on the terminal itself", c => c.Do(() =>
    {
        try
        {
            File.WriteAllText("/dev/tty", "KNOCK KNOCK");
            UI.Say("somebody saw it");
        }
        catch (IOException)
        {
            UI.Say("there is no terminal");
        }
    }))
    .Command("wait", "Waits until somebody stops it", c => c.Do(async cancel =>
    {
        Note("waits");
        try
        {
            await Task.Delay(Timeout.Infinite, cancel);
        }
        finally
        {
            Note("cleaned");
        }
    }))
    .Command("stubborn", "Does not listen", c => c.Do(() =>
    {
        using var no = PosixSignalRegistration.Create(PosixSignal.SIGINT, signal => signal.Cancel = true);
        Note("stubborn");
        Thread.Sleep(Timeout.Infinite);
    }))
    .Command("start", "Starts another program, which goes on", c => c.Do(() =>
    {
        Process.Start(new ProcessStartInfo(Environment.ProcessPath!, ["stubborn"]) { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true });
        while (!File.Exists(Path.Combine(folder, "stubborn"))) Thread.Sleep(10);
    }))
    .Command("leave", "Ends everything at once", c => c.Do(() => { Console.WriteLine("Bye"); Environment.Exit(7); }))
    .Command("much", "Writes too much", c => c.Do(() =>
    {
        string line = new('x', 999);
        for (int i = 0; i < 3000; i++) Console.WriteLine(line);
    }))
    .Command("login", "Needs a secret", c => c.Option<string>("token", "The key").FromEnvironment("SHOP_TOKEN").AskSecret()
        .Do(token => UI.Say($"{token.Length} {Environment.CommandLine.Contains(token)}")))
    .Command("where", "Says how it was started", c => c.Do(() => UI.Say($"colors {Environment.GetEnvironmentVariable("NO_COLOR")} pipe {Console.IsInputRedirected && Console.IsOutputRedirected}")))
    .RunAsync(args);

static string Wide() => "WIDE";
'''


def alive(pid):
    if WINDOWS:
        return str(pid) in subprocess.run(["tasklist", "/FI", f"PID eq {pid}", "/NH"], capture_output=True, text=True).stdout
    try:
        os.kill(pid, 0)
        return True
    except ProcessLookupError:
        return False


def until(true, seconds=LONGEST):
    end = time.monotonic() + seconds
    while time.monotonic() < end:
        if true():
            return True
        time.sleep(0.02)
    return False


class Agent:
    """Starts the server and talks to it, one message on each line."""

    def __init__(self, app, folder, *words, new=False, **more):
        self.app, self.folder, self.new, self.last, self.stray = app, folder, new, 0, []
        for name in ("waits", "cleaned", "stubborn"):
            if os.path.exists(os.path.join(folder, name)):
                os.remove(os.path.join(folder, name))
        # A build server is never asked, but a person's computer is.
        self.env = {**{name: value for name, value in os.environ.items() if name != "CI"}, "SHOP_FOLDER": folder, **more.pop("env", {})}
        self.process = subprocess.Popen([app, "mcp", *words], stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.PIPE, env=self.env, **more)
        self.lines, self.answers = queue.Queue(), {}
        threading.Thread(target=self._listen, daemon=True).start()

    def _listen(self):
        for line in self.process.stdout:
            self.lines.put(line)
        self.lines.put(None)

    def say(self, message):
        line = message if isinstance(message, bytes) else json.dumps(message, ensure_ascii=False).encode()
        self.process.stdin.write(line + b"\n")
        self.process.stdin.flush()

    def send(self, method, params=None):
        """Sends a request and gives back its number."""
        self.last += 1
        params = dict(params or {})
        if self.new:
            params["_meta"] = NEW
        self.say({"jsonrpc": "2.0", "id": self.last, "method": method, "params": params})
        return self.last

    def answer(self, id, seconds=LONGEST):
        """The answer with this number. The others wait for whoever wants them."""
        end = time.monotonic() + seconds
        while id not in self.answers:
            line = self.lines.get(timeout=max(0.01, end - time.monotonic()))
            if line is None:
                raise EOFError("the server has ended")
            message = json.loads(line)
            if "id" in message:
                self.answers[message["id"]] = message
            else:
                self.stray.append(message)
        return self.answers.pop(id)

    def ask(self, method, params=None):
        return self.answer(self.send(method, params))

    def call(self, tool, **arguments):
        """Uses a tool. All texts of the result, and the result."""
        result = self.ask("tools/call", {"name": tool, "arguments": arguments})["result"]
        return "\n".join(block["text"] for block in result["content"]), result

    def has_note(self, name):
        path = os.path.join(self.folder, name)
        return os.path.exists(path) and os.path.getsize(path) > 0

    def noted(self, name):
        """The number of the command that has written this note."""
        assert until(lambda: self.has_note(name)), f"no note \"{name}\" from the command"
        with open(os.path.join(self.folder, name)) as note:
            return int(note.read())

    def leave(self):
        """Goes away, as an agent does. How long the server needs to end, and its exit code."""
        begin = time.monotonic()
        self.process.stdin.close()
        code = self.process.wait(LONGEST)
        return time.monotonic() - begin, code

    def close(self):
        if self.process.poll() is None:
            self.process.kill()
        self.process.wait()


def in_time(measure):
    """Agents wait about two seconds for the end of a server, and a command has only so long to clean up. When many more programs want to work than this
    computer has processors, a late end says nothing about the server. Then it is measured again, three times at most."""
    for _ in range(3):
        cleaned, seconds = measure()
        why = "a command could not clean up" if not cleaned else f"the server needs {seconds:.1f} s to end" if seconds >= 2.5 else None
        if why is None:
            return
        if WINDOWS or os.getloadavg()[0] < 2 * os.cpu_count():
            break
    raise AssertionError(why)


# ---------------------------------------------------------------------- the cases

def older_way(start):
    agent = start()
    hello = agent.ask("initialize", {"protocolVersion": "2025-06-18", "capabilities": {}, "clientInfo": {"name": "check", "version": "1"}})["result"]
    assert (hello["protocolVersion"], hello["serverInfo"]) == ("2025-06-18", {"name": "shop", "version": "2.1"}), hello
    agent.say({"jsonrpc": "2.0", "method": "notifications/initialized"})
    tools = agent.ask("tools/list")["result"]["tools"]
    assert [tool["name"] for tool in tools] == ["list", "say", "plain", "close", "other", "ask", "knock", "wait", "stubborn", "start", "leave", "much", "login", "where"], tools
    text, result = agent.call("list")
    assert result["structuredContent"] == {"result": [{"name": "Apples", "freeSpace": 3}, {"name": WIDE, "freeSpace": 12.5}]}, result
    assert json.loads(text) == result["structuredContent"]["result"], text
    seconds, code = agent.leave()
    assert seconds < 2 and code == 0, f"the server needs {seconds:.1f} s to end, code {code}"
    assert not agent.stray and agent.process.stderr.read() == b"", "the server says more than it was asked"


def new_way(start):
    agent = start(new=True)
    about = agent.ask("server/discover")["result"]
    assert about["resultType"] == "complete" and "2026-07-28" in about["supportedVersions"], about
    assert len(agent.ask("tools/list")["result"]["tools"]) == 14
    _, result = agent.call("list")
    assert result["structuredContent"] == [{"name": "Apples", "freeSpace": 3}, {"name": WIDE, "freeSpace": 12.5}], result
    agent.leave()


def only_safe_ones(start):
    agent = start("--read-only")
    assert [tool["name"] for tool in agent.ask("tools/list")["result"]["tools"]] == ["list"]
    assert agent.ask("tools/call", {"name": "close"})["error"]["code"] == -32602


def every_text_arrives(start):
    agent = start()
    for text in (WIDE, "--help", "a \"b\" 'c' \\ \\\" %PATH% $HOME `id` & | > < ^ ; *", "", "C:\\dir\\", "one\ntwo", "ends with \\"):
        got, result = agent.call("say", text=text)
        expected = text if text else "Done. It wrote nothing."
        assert got == expected and "isError" not in result, f"{text!r} became {got!r}"
    assert agent.call("plain", text="Zoë")[0] == "Zoë", agent.call("plain", text="Zoë")[0]


def a_pipe_of_git_bash(start):
    """The shell says with a variable that its pipes are UTF-8, also on Windows."""
    agent = start()
    env = {**{name: value for name, value in agent.env.items() if not name.startswith("LC_")}, "LANG": "en_US.UTF-8"}
    done = subprocess.run([agent.app, "say", WIDE], env=env, capture_output=True, timeout=LONGEST)
    assert done.stdout.decode("utf-8", "replace").strip() == WIDE, done


def errors(start):
    agent = start()
    text, result = agent.call("close")
    assert result["isError"] and text == "✗ Nobody is here\nExit code 3: It is closed already", text
    text, result = agent.call("say", text="a", times="often")
    assert result["isError"] and "--times" in text and "often" in text, text
    text, result = agent.call("say", txt="a")
    assert result["isError"] and "Did you mean text?" in text, text
    text, result = agent.call("leave")
    assert result["isError"] and text == "Bye\nExit code 7", text
    for line in (b"{", b"\xff\xfe", b"[]", b"null"):
        agent.say(line)
    assert agent.call("say", text="still here")[0] == "still here"


def other_programs(start):
    agent = start()
    text, _ = agent.call("other")
    assert text == "from another program", repr(text)
    assert not agent.stray, agent.stray  # it is in the result and not between the messages


def nobody_is_asked(start):
    agent = start()
    begin = time.monotonic()
    text, result = agent.call("ask")
    assert result["isError"] and "needs an answer, but there is no terminal" in text, text
    assert text.endswith("\nPerhaps this answers it: --name <text>\nExit code 2"), text
    assert time.monotonic() - begin < 30, "it waited for an answer"
    assert agent.call("ask", name="Ann")[0] == "Hello Ann"  # so the next call can do it


def too_much(start):
    agent = start()
    text, _ = agent.call("much")
    assert 990_000 <= len(text) < 1_100_000, len(text)
    assert "characters more, which are not here." in text[-60:], text[-60:]


def a_secret(start):
    agent = start()
    text, _ = agent.call("login", token="abc-123")
    assert text == "7 no", text  # it does not stand in the words that everybody can read
    text, _ = agent.call("where")
    assert text == "colors 1 pipe yes", text
    agent = start(env={"SHOP_TOKEN": "12345"})
    login = next(tool for tool in agent.ask("tools/list")["result"]["tools"] if tool["name"] == "login")
    assert "properties" not in login["inputSchema"], login
    text, _ = agent.call("login")
    assert text == "5 no", text


def a_cancelled_call(start):
    agent = start()
    id = agent.send("tools/call", {"name": "wait"})
    pid = agent.noted("waits")
    agent.say({"jsonrpc": "2.0", "method": "notifications/cancelled", "params": {"requestId": id, "reason": "enough"}})
    assert until(lambda: not alive(pid)), "the command goes on"
    assert WINDOWS or agent.noted("cleaned") == pid, "the command could not clean up"
    assert agent.call("say", text="next")[0] == "next"
    assert id not in agent.answers, "a cancelled call has an answer"


def a_call_that_does_not_listen(start):
    agent = start()
    id = agent.send("tools/call", {"name": "stubborn"})
    pid = agent.noted("stubborn")
    begin = time.monotonic()
    agent.say({"jsonrpc": "2.0", "method": "notifications/cancelled", "params": {"requestId": id}})
    assert until(lambda: not alive(pid)), "the command goes on for ever"
    assert WINDOWS or time.monotonic() - begin > 4, "it had no time to end by itself"


def the_agent_goes_away(start):
    """It closes the input, and when the server is still there after a while, it stops it. Until then a command may clean up."""
    def measure():
        agent = start()
        agent.send("tools/call", {"name": "wait"})
        agent.send("tools/call", {"name": "stubborn"})
        pids = [agent.noted("waits"), agent.noted("stubborn")]
        agent.process.stdin.close()
        # Windows knows no Ctrl+C for a program without a window, so there the commands and the server end at once.
        cleaned = WINDOWS or until(lambda: agent.has_note("cleaned") or agent.process.poll() is not None) and agent.has_note("cleaned")
        begin = time.monotonic()
        if not WINDOWS:
            agent.process.terminate()
        agent.process.wait(LONGEST)
        seconds = time.monotonic() - begin
        assert until(lambda: not any(map(alive, pids)), 5), "a command goes on without the agent"
        return cleaned, seconds

    in_time(measure)


def the_agent_is_gone(start):
    """It was ended itself and stops nobody any more. A command that does not listen must not go on for ever."""
    agent = start()
    agent.send("tools/call", {"name": "stubborn"})
    pid = agent.noted("stubborn")
    seconds, _ = agent.leave()
    assert WINDOWS or seconds > 4, "the command had no time to end by itself"
    assert until(lambda: not alive(pid), 5), "a command goes on without the agent"


def the_system_stops_it(start):
    def measure():
        agent = start()
        agent.send("tools/call", {"name": "wait"})
        pid = agent.noted("waits")
        begin = time.monotonic()
        agent.process.terminate()  # on Windows nobody is asked, the server is gone at once
        agent.process.wait(LONGEST)
        seconds = time.monotonic() - begin
        assert until(lambda: not alive(pid), 5), "a command goes on without the server"
        return WINDOWS or agent.has_note("cleaned"), seconds

    in_time(measure)


def what_a_command_started_goes_on(start):
    """A command that starts a server and ends: the server is wanted, so it stays when the agent goes away."""
    agent = start()
    text, result = agent.call("start")
    assert "isError" not in result, text
    pid = agent.noted("stubborn")
    try:
        agent.leave()
        time.sleep(0.5)
        assert alive(pid), "the program was ended too"
    finally:
        os.kill(pid, getattr(signal, "SIGKILL", signal.SIGTERM))


def many_calls(start):
    agent = start()
    ids = [agent.send("tools/call", {"name": "say", "arguments": {"text": f"number {i}"}}) for i in range(60)]
    for i, id in enumerate(ids):
        text = agent.answer(id)["result"]["content"][0]["text"]
        assert text == f"number {i}", text


CASES = [older_way, new_way, only_safe_ones, every_text_arrives, a_pipe_of_git_bash, errors, other_programs, nobody_is_asked, too_much, a_secret, a_cancelled_call,
         a_call_that_does_not_listen, the_agent_goes_away, the_agent_is_gone, the_system_stops_it, what_a_command_started_goes_on, many_calls]


# ---------------------------------------------------------------------- an agent in a terminal

def in_terminal(app, folder, as_group):
    """The agent itself, in a terminal. Some agents start a server in a group of its own, others do not."""
    with open(os.path.join(folder, "result"), "w") as out:
        try:
            agent = Agent(app, folder, preexec_fn=os.setpgrp if as_group else None)
            knock, ask = agent.call("knock")[0], agent.call("ask")[0]
            assert knock == "there is no terminal", knock
            assert "needs an answer, but there is no terminal" in ask, ask
            agent.leave()
            out.write("ok")
        except BaseException as error:
            out.write(f"{type(error).__name__}: {error}")


def terminal(app, folder, as_group):
    import pty
    pid, master = pty.fork()
    if pid == 0:
        os.execvp(sys.executable, [sys.executable, os.path.abspath(__file__), "--in-terminal", app, folder, "1" if as_group else ""])
    seen, end = b"", time.monotonic() + 2 * LONGEST
    while time.monotonic() < end:
        try:
            data = os.read(master, 4096)
        except OSError:
            break
        if not data:
            break
        seen += data
    os.close(master)
    os.waitpid(pid, 0)
    with open(os.path.join(folder, "result")) as result:
        said = result.read()
    assert said == "ok", said
    assert seen == b"", f"this came onto the terminal of the agent: {seen[:200]!r}"


# ---------------------------------------------------------------------- the run

def build(work):
    with open(os.path.join(work, "shop.csproj"), "w") as f:
        f.write('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>'
                '<Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings></PropertyGroup><ItemGroup>'
                f'<Reference Include="Consolette"><HintPath>{LIBRARY}</HintPath></Reference></ItemGroup></Project>')
    with open(os.path.join(work, "Program.cs"), "w", encoding="utf-8") as f:
        f.write(PROGRAM.replace("WIDE", WIDE.replace('"', '\\"')))
    if os.path.exists(os.path.join(ROOT, "global.json")):
        shutil.copy(os.path.join(ROOT, "global.json"), work)
    done = subprocess.run(["dotnet", "build", work, "-c", "Release", "-v", "q", "--nologo"], capture_output=True, text=True, timeout=300)
    if done.returncode:
        print(done.stdout[-2000:])
        sys.exit("agent_check: the test program does not build")
    return os.path.join(work, "bin", "Release", "net10.0", "shop.exe" if WINDOWS else "shop")


def main():
    if len(sys.argv) > 1 and sys.argv[1] == "--in-terminal":
        return in_terminal(sys.argv[2], sys.argv[3], bool(sys.argv[4]))
    # A shell starts background jobs with SIGINT ignored, and all programs below inherit that. Set it back to normal.
    signal.signal(signal.SIGINT, signal.default_int_handler)
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    if not os.path.exists(LIBRARY):
        sys.exit("agent_check: build the solution first (dotnet build Consolette.slnx -c Release)")
    work = os.path.realpath(tempfile.mkdtemp(prefix="consolette-agent-"))
    app = build(work)
    results = {}

    def run(name, case):
        folder, agents = tempfile.mkdtemp(prefix="notes-", dir=work), []

        def start(*words, **more):
            agents.append(Agent(app, folder, *words, **more))
            return agents[-1]
        try:
            case(start, folder)
            results[name] = None
        except Exception as error:
            results[name] = f"{type(error).__name__}: {error}"
        finally:
            for agent in agents:
                agent.close()

    cases = [(case.__name__, lambda start, folder, case=case: case(start)) for case in CASES]
    if not WINDOWS:
        cases += [(f"in_a_terminal_{'as_a_group' if group else 'with_the_agent'}", lambda start, folder, group=group: terminal(app, folder, group)) for group in (False, True)]
    waiting = [threading.Thread(target=run, args=case) for case in cases]
    for one in waiting:
        one.start()
    for one in waiting:
        one.join()
    failed = 0
    for name, _ in cases:
        why = results.get(name, "it did not run")
        print(("FAIL " if why else "PASS ") + name)
        if why:
            failed += 1
            print("     ", why.replace("\x1b", "<ESC>")[:600])
    shutil.rmtree(work, ignore_errors=True)
    print(f"agent_check: {len(cases)} checks, {failed} FAILED")
    sys.exit(1 if failed else 0)


if __name__ == "__main__":
    main()
