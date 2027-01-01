#!/usr/bin/env python3
"""A hundred people use a program as a page at the same time. It looks whether everybody gets only their own texts, and measures how long they wait for
a new picture after a key and what the server needs for all of them.

usage: python3 tests/remote/people_check.py [people]     build the solution first (Release)

The limits leave room for a computer that has other work too. How long that one lets a program wait is measured at the same time, with a program that only
gives back what it gets. And it measures again when it was too long: other work comes and goes, but a slow server is always slow. What it prints is for a
quiet computer.
"""
import asyncio, base64, os, random, re, signal, socket, struct, subprocess, sys, tempfile, textwrap, shutil, threading, time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from serve_check import SHOWCASE, Server, build

PEOPLE = int(sys.argv[1]) if len(sys.argv) > 1 else 100
KEYS = 25
CODES = re.compile(r"\x1b(?:\[[0-?]*[ -/]*[@-~]|\][^\x07\x1b]*(?:\x07|\x1b\\)|.)")
problems = []


def test(name, good, detail=""):
    if not good:
        problems.append(name)
        print(f"FAIL {name}" + ("\n" + textwrap.indent(str(detail)[:600], " " * 6, lambda line: True) if detail != "" else ""), flush=True)


class Page:
    """The page of one person, without a browser."""

    def __init__(self, number, port):
        self.number, self.port, self.text, self.got, self.said, self.end, self.times, self.word = number, port, "", 0, 0, None, [], ""
        self.news = asyncio.Event()

    async def open(self):
        self.reader, self.writer = await asyncio.open_connection("127.0.0.1", self.port)
        host = f"127.0.0.1:{self.port}"
        self.writer.write((f"GET /terminal HTTP/1.1\r\nHost: {host}\r\nOrigin: http://{host}\r\nConnection: Upgrade\r\nUpgrade: websocket\r\nSec-WebSocket-Version: 13\r\n"
                           f"Sec-WebSocket-Key: {base64.b64encode(os.urandom(16)).decode()}\r\n\r\n").encode())
        assert (await self.reader.readuntil(b"\r\n\r\n")).startswith(b"HTTP/1.1 101")
        self.reads = asyncio.create_task(self.read())
        self.send(1, b"start 100 30 dark full -")
        return self

    def send(self, kind, data):
        size = bytes([128 | len(data)]) if len(data) < 126 else b"\xfe" + struct.pack(">H", len(data))
        self.writer.write(bytes([128 | kind]) + size + bytes(4) + data)

    def types(self, keys):
        self.news.clear()
        self.send(2, keys.encode())

    async def read(self):
        while True:
            try:
                kind, size = await self.reader.readexactly(2)
                if size >= 126:
                    size = int.from_bytes(await self.reader.readexactly(2 if size == 126 else 8), "big")
                data = await self.reader.readexactly(size)
            except (asyncio.IncompleteReadError, ConnectionError):
                break
            if kind & 15 == 8:
                self.end = int.from_bytes(data[:2], "big")
                self.send(8, data)
                break
            if kind & 15 == 9:
                self.send(10, data)
            if kind & 15 != 2:
                continue
            self.text += data.decode("utf-8", "replace")
            self.got += size
            if self.got - self.said >= 16384:
                self.said = self.got
                self.send(1, f"got {self.got}".encode())
            self.news.set()
        self.writer.close()
        self.news.set()

    async def sees(self, text):
        async with asyncio.timeout(30):
            while text not in CODES.sub("", self.text):
                self.news.clear()
                await self.news.wait()
                assert self.end is None or text in CODES.sub("", self.text), f"person {self.number} does not see {text!r}, the end is {self.end}"
        return self

    async def works(self):
        """Half of the people write words, the others go through a list that fills the window. Nobody waits for the others."""
        dice, self.times = random.Random(self.number), []
        for _ in range(KEYS):
            await asyncio.sleep(dice.uniform(.05, .25))
            key = dice.choice("abcdefghijklmnopqrstuvwxyz") if self.number % 2 else "\x1b[B"
            self.word += key
            begun = time.perf_counter()
            self.types(key)
            await asyncio.wait_for(self.news.wait(), 30)
            self.times.append((time.perf_counter() - begun) * 1000)


# A key goes over three threads of a server: one hears that something has come, one reads it, and one draws. A busy computer lets each of them wait for its
# turn. So here it goes over three as well, and nobody does anything with it.
ECHO = """import socket, threading
from queue import SimpleQueue
def hears(line, reads):
    while data := line.recv(99): reads.put(data)
def reads(comes, draws):
    while True: draws.put(comes.get())
def draws(comes, line):
    while True: line.sendall(comes.get())
server = socket.create_server(("127.0.0.1", 0))
print(server.getsockname()[1], flush=True)
while True:
    line, one, two = server.accept()[0], SimpleQueue(), SimpleQueue()
    for work in ((hears, line, one), (reads, one, two), (draws, two, line)): threading.Thread(target=work[0], args=work[1:], daemon=True).start()
"""


async def waits(port, number):
    """Somebody in the same rhythm whose server has nothing to do. So this is what the computer needs by itself."""
    reader, writer = await asyncio.open_connection("127.0.0.1", port)
    dice, times = random.Random(number), []
    for _ in range(KEYS):
        await asyncio.sleep(dice.uniform(.05, .25))
        begun = time.perf_counter()
        writer.write(b"a")
        await reader.readexactly(1)
        times.append((time.perf_counter() - begun) * 1000)
    writer.close()
    return sorted(times)[len(times) // 2]


def used(pid):
    """The seconds of work and the megabytes of a process."""
    if os.path.exists(f"/proc/{pid}/stat"):
        parts = open(f"/proc/{pid}/stat").read().rsplit(")", 1)[1].split()
        memory = int(re.search(r"VmRSS:\s+(\d+)", open(f"/proc/{pid}/status").read()).group(1))
        return (int(parts[11]) + int(parts[12])) / os.sysconf("SC_CLK_TCK"), memory / 1024
    clock, memory = subprocess.run(["ps", "-o", "time=,rss=", "-p", str(pid)], capture_output=True, text=True).stdout.split()
    return sum(float(part) * 60 ** i for i, part in enumerate(reversed(clock.split(":")))), int(memory) / 1024


async def typing(pid, pages):
    """Everybody types. Says how long the slowest person waits for a new picture, and how long the computer needs by itself."""
    begun, before = time.perf_counter(), used(pid)[0]
    with subprocess.Popen([sys.executable, "-c", ECHO], stdout=subprocess.PIPE, text=True) as echo:
        others = asyncio.gather(*[waits(port, number) for port in [int(echo.stdout.readline())] for number in range(PEOPLE // 5)])
        await asyncio.gather(*[page.works() for page in pages])
        seconds = time.perf_counter() - begun
        computer = max(await others)
        echo.kill()
    times = sorted(time for page in pages for time in page.times)
    slowest = max(sorted(page.times)[len(page.times) // 2] for page in pages)
    print(f"  everybody types: a key and its new picture take {times[len(times) // 2]:.1f} ms, 99 of 100 less than {times[len(times) * 99 // 100]:.0f} ms, "
          f"the slowest person {slowest:.1f} ms ({len(times) / seconds:.0f} keys in a second, {(used(pid)[0] - before) / seconds * 100:.0f} % of one core), the computer by itself {computer:.1f} ms")
    test("every key has its picture", len(times) == PEOPLE * KEYS, len(times))
    return slowest, computer


async def measure(server):
    pid = server.process.pid
    begun = time.perf_counter()
    pages = await asyncio.gather(*[Page(i, server.port).open() for i in range(PEOPLE)])
    await asyncio.gather(*[page.sees("? What") for page in pages])
    print(f"  {PEOPLE} people open the page: the last one sees the program after {time.perf_counter() - begun:.2f} s")
    if PEOPLE == 100:
        late = await Page(PEOPLE, server.port).open()
        await asyncio.wait_for(late.reads, 10)
        test("the next one hears that all places are taken", late.end == 4002, late.end)

    for page in pages:
        page.types("words\r" if page.number % 2 else "list\r")
    await asyncio.gather(*[page.sees("? Word" if page.number % 2 else "at 1, took") for page in pages])
    await asyncio.sleep(.5)
    before, _ = used(pid)
    await asyncio.sleep(4)
    work, memory = used(pid)
    idle = (work - before) / 4 * 100
    print(f"  nobody does anything: {idle:.0f} % of one processor core, {memory:.0f} MB for everybody together")
    test("people who only look cost little", idle < 40, idle)
    test("the memory stays small", memory < 300, memory)

    for look in range(3):
        if look: await asyncio.sleep(10)
        slowest, computer = await typing(pid, pages)
        if slowest < 100 + 2 * computer: break
    test("a new picture comes at once, also for the slowest person", slowest < 100 + 2 * computer, f"{slowest:.1f} ms, and the computer by itself needs {computer:.1f} ms")
    words = [page.word for page in pages]

    for page in pages:
        page.types("\r" if page.number % 2 else "\r" + "q")
    await asyncio.gather(*[page.sees(f"got <{word}>") for page, word in zip(pages, words) if page.number % 2])
    for page in pages[1::2]:
        page.types("end\r")
    await asyncio.wait_for(asyncio.gather(*[page.reads for page in pages]), 30)
    test("everybody comes to the end", all(page.end == 1000 for page in pages), [page.end for page in pages])
    strange = [(page.number, other) for page, word in zip(pages, words) for other, theirs in enumerate(words) if other != page.number and other % 2 and theirs in CODES.sub("", page.text)]
    test("nobody sees the words of somebody else", not strange, strange)


async def stuck(folder, name):
    """A page that does not read any more holds up its own program, but not the end of the server."""
    server = Server(folder)
    try:
        page, other = await Page(0, server.port).open(), await Page(1, server.port).open()
        await asyncio.gather(page.sees("? What"), other.sees("? What"))
        page.types("flood\r")
        await page.sees("? Word")
        page.said = 1 << 40  # from now on it does not say that it has read something
        other.types("begin\r")
        async with asyncio.timeout(30):
            while page.got < 256 * 1024:
                await asyncio.sleep(.02)
        await asyncio.sleep(.2)
        server.process.send_signal(name)
        begun = time.monotonic()
        while server.process.poll() is None and time.monotonic() - begun < 10:
            await asyncio.sleep(.05)
        test(f"a page that reads nothing does not hold up the end of the server after {name.name}", server.process.poll() is not None, f"it still runs after {time.monotonic() - begun:.0f} s")
        page.reads.cancel()
    finally:
        output = server.end()
    test("and the server says nothing about it", output == "", output)


def taken(folder):
    """Another program has the port at 127.0.0.1, and this one wants it at all addresses. A Mac and Windows let both in, and who opens the page here finds the other one."""
    for busy in (False, True):
        with socket.create_server(("127.0.0.1", 0)) as other:
            port = other.getsockname()[1]
            program = subprocess.Popen([os.path.join(folder, "out", "check"), str(port), folder], stdin=subprocess.DEVNULL, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
            done = threading.Event()
            slows = threading.Thread(target=slow, args=(program, done))
            if busy:
                slows.start()
            try:
                said = program.communicate(timeout=60)[0]
            except subprocess.TimeoutExpired:
                program.kill()
                said = "it runs: " + program.communicate()[0]
            done.set()
            if busy:
                slows.join()
            test("a port that another program has is not taken" + (", also by a program that hardly gets any time" if busy else ""),
                 f"Another program uses port {port}." in said and program.returncode != 0, said)


def slow(program, done):
    """Gives a program only a moment of time now and then, like a computer with too much other work: what it waits for is there long before it looks."""
    end = time.monotonic() + 20
    while not done.is_set() and program.poll() is None and time.monotonic() < end:
        program.send_signal(signal.SIGSTOP)
        time.sleep(.21)
        program.send_signal(signal.SIGCONT)
        time.sleep(.004)


async def ends(folder):
    await asyncio.gather(stuck(folder, signal.SIGTERM), stuck(folder, signal.SIGHUP))  # "kill", and a terminal window that is closed


def main():
    if not os.path.exists(os.path.join(SHOWCASE, "Consolette.Showcase.dll")):
        sys.exit("people check: build the solution first (dotnet build Consolette.slnx -c Release)")
    folder = os.path.realpath(tempfile.mkdtemp(prefix="consolette-people-"))
    try:
        builds = build(folder)
        said, _ = builds.communicate(timeout=240)
        if builds.returncode:
            sys.exit("people check: the program for the test does not build\n" + said[-3000:])
        server = Server(folder)
        try:
            asyncio.run(measure(server))
        finally:
            output = server.end()
        test("nothing goes wrong at the server", output == "", output)
        asyncio.run(ends(folder))
        taken(folder)
    finally:
        shutil.rmtree(folder, ignore_errors=True)
    print("people check: " + ("green" if not problems else f"RED, {len(problems)} problems"))
    sys.exit(1 if problems else 0)


if __name__ == "__main__":
    main()
