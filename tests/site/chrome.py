"""A headless Chrome that a test drives like a person: real keys, real sizes, light and dark. Only the standard library is needed.

    with Chrome(path) as chrome:
        page = chrome.page("http://127.0.0.1:8000/table.html", 1280, 900, dark=False)
        page.press("ArrowDown", "Control+k")
        page.run("document.title")
"""
import base64, json, os, subprocess, tempfile, time

CODES = {"Enter": ("\r", 13), "Tab": ("", 9), "Escape": ("", 27), "Backspace": ("", 8), " ": (" ", 32),
         "ArrowLeft": ("", 37), "ArrowUp": ("", 38), "ArrowRight": ("", 39), "ArrowDown": ("", 40)}


HELD = {"Alt": 1, "Control": 2, "Meta": 4, "Shift": 8}

# A page that nobody sees gets one turn in a second, and every film is too slow there. It was so when the screen of a Mac went off in the middle of a test.
AWAKE = ("--disable-background-timer-throttling", "--disable-renderer-backgrounding")


class Chrome:
    """Chrome reads orders from one pipe and answers into another one, each of them ends with a zero."""

    def __init__(self, path, *more):
        self.folder = tempfile.TemporaryDirectory()
        order_read, self.orders = os.pipe()
        self.answers, answer_write = os.pipe()

        def wire():  # Chrome wants them as number 3 and 4
            read, write = os.dup(order_read), os.dup(answer_write)
            os.dup2(read, 3)
            os.dup2(write, 4)

        self.process = subprocess.Popen([path, "--headless=new", "--disable-gpu", "--no-first-run", "--remote-debugging-pipe", *AWAKE, *more,
                                         f"--user-data-dir={self.folder.name}/profile", "about:blank"],
                                        preexec_fn=wire, close_fds=False, stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        os.close(order_read)
        os.close(answer_write)
        self.number, self.rest, self.events = 0, b"", []

    def __enter__(self):
        return self

    def __exit__(self, *_):
        try:
            self.order("Browser.close")
        except (OSError, RuntimeError):
            pass
        try:
            self.process.wait(10)
        except subprocess.TimeoutExpired:
            self.process.kill()
            self.process.wait()
        os.close(self.orders)
        os.close(self.answers)
        self.folder.cleanup()

    def order(self, method, session=None, **values):
        self.number += 1
        message = {"id": self.number, "method": method, "params": values}
        if session:
            message["sessionId"] = session
        os.write(self.orders, json.dumps(message).encode() + b"\0")
        while True:
            answer = self._read()
            if answer.get("id") == self.number:
                if "error" in answer:
                    raise RuntimeError(f"{method}: {answer['error']['message']}")
                return answer["result"]
            self.events.append(answer)

    def _read(self):
        while b"\0" not in self.rest:
            part = os.read(self.answers, 1 << 16)
            if not part:
                raise RuntimeError("Chrome has ended")
            self.rest += part
        message, self.rest = self.rest.split(b"\0", 1)
        return json.loads(message)

    def page(self, address, width, height, dark=False, touch=False, calm=False):
        return Page(self, address, width, height, dark, touch, calm)


class Page:
    def __init__(self, chrome, address, width, height, dark, touch, calm):
        self.chrome = chrome
        target = chrome.order("Target.createTarget", url="about:blank")["targetId"]
        self.target, self.session = target, chrome.order("Target.attachToTarget", targetId=target, flatten=True)["sessionId"]
        for domain in ("Page", "Runtime", "Network"):
            self.order(domain + ".enable")
        self.order("Emulation.setEmulatedMedia", features=[{"name": "prefers-color-scheme", "value": "dark" if dark else "light"},
                                                              {"name": "prefers-reduced-motion", "value": "reduce" if calm else "no-preference"}])
        self.order("Emulation.setFocusEmulationEnabled", enabled=True)
        self.size(width, height, touch)
        self.go(address)

    def order(self, method, **values):
        return self.chrome.order(method, self.session, **values)

    def size(self, width, height, touch=False):
        self.order("Emulation.setDeviceMetricsOverride", width=width, height=height, deviceScaleFactor=2, mobile=touch)
        self.order("Emulation.setTouchEmulationEnabled", enabled=touch)

    def go(self, address):
        self.order("Page.navigate", url=address)
        self.wait("document.readyState === 'complete'", 15)

    def run(self, script):
        """The value of a script in the page. A promise is awaited."""
        answer = self.order("Runtime.evaluate", expression=script, awaitPromise=True, returnByValue=True)
        if "exceptionDetails" in answer:
            raise RuntimeError(answer["exceptionDetails"].get("exception", {}).get("description", "error") + " in " + script[:200])
        return answer["result"].get("value")

    def wait(self, script, seconds=10):
        """Waits until the script says something that is true, and returns it. False when the time is over."""
        end = time.monotonic() + seconds
        while time.monotonic() < end:
            try:
                if value := self.run(script):
                    return value
            except RuntimeError:  # the page is changing
                pass
            time.sleep(.03)
        return False

    def press(self, *keys):
        """Presses keys one after the other. "Control+k" and "Meta+k" hold the first key down."""
        for key in keys:
            held = HELD.get(key.partition("+")[0], 0) if len(key) > 1 else 0
            key = key.partition("+")[2] if held else key
            text, code = CODES.get(key, (key, ord(key.upper()) if len(key) == 1 else 0))
            text = "" if held else text
            values = {"key": key, "windowsVirtualKeyCode": code, "modifiers": held}
            self.order("Input.dispatchKeyEvent", type="keyDown", **values, **({"text": text} if text else {}))
            self.order("Input.dispatchKeyEvent", type="keyUp", **values)

    def middle(self, selector):
        return self.run(f"(() => {{ const e = document.querySelector({json.dumps(selector)}); e.scrollIntoView({{ block: 'center', behavior: 'instant' }});"
                        " const r = e.getBoundingClientRect(); return [r.x + r.width / 2, r.y + r.height / 2]; })()")

    def click(self, selector):
        """Presses the mouse on the middle of an element, like a person: something that lies above it gets the click."""
        self.click_at(*self.middle(selector))

    def click_at(self, x, y):
        for kind in ("mousePressed", "mouseReleased"):
            self.order("Input.dispatchMouseEvent", type=kind, x=x, y=y, button="left", clickCount=1)

    def click_text(self, selector, text):
        """Presses the mouse on a text that stands somewhere inside of an element, for example on a row of a picture."""
        self.middle(selector)  # scrolls to it
        place = self.run(f"""(() => {{
          const letters = document.createTreeWalker(document.querySelector({json.dumps(selector)}), NodeFilter.SHOW_TEXT), text = {json.dumps(text)};
          while (letters.nextNode()) {{
            const node = letters.currentNode, at = node.data.indexOf(text), range = document.createRange();
            if (at < 0 || !node.parentElement.offsetHeight) continue;
            range.setStart(node, at);
            range.setEnd(node, at + text.length);
            const box = range.getBoundingClientRect();
            return [box.left + box.width / 2, box.top + box.height / 2];
          }}
        }})()""")
        if not place:
            raise RuntimeError(f"there is no '{text}' in {selector}")
        self.click_at(*place)

    def turn(self, selector, down):
        """Turns the wheel above an element, by so many pixels."""
        x, y = self.middle(selector)
        self.order("Input.dispatchMouseEvent", type="mouseWheel", x=x, y=y, deltaX=0, deltaY=down)

    def drag(self, selector, right):
        """Takes an element with the mouse and moves it to the right, or to the left when the number is negative."""
        x, y = self.middle(selector)
        self.order("Input.dispatchMouseEvent", type="mousePressed", x=x, y=y, button="left", clickCount=1)
        for part in (1, 2, 3, 4):
            self.order("Input.dispatchMouseEvent", type="mouseMoved", x=x + right * part / 4, y=y, button="left", buttons=1)
        self.order("Input.dispatchMouseEvent", type="mouseReleased", x=x + right, y=y, button="left", clickCount=1)

    def media(self, **features):
        """Another wish of the person: media(prefers_reduced_motion="reduce")."""
        self.order("Emulation.setEmulatedMedia", features=[{"name": name.replace("_", "-"), "value": value} for name, value in features.items()])

    def picture(self, path, whole=False):
        data = self.order("Page.captureScreenshot", format="png", captureBeyondViewport=whole,
                          **({"clip": {"x": 0, "y": 0, "width": self.run("innerWidth"), "height": self.run("document.documentElement.scrollHeight"), "scale": 1}} if whole else {}))
        with open(path, "wb") as file:
            file.write(base64.b64decode(data["data"]))

    def requests(self):
        """The addresses that this page has loaded until now."""
        return [e["params"]["request"]["url"] for e in self.chrome.events if e.get("method") == "Network.requestWillBeSent" and e.get("sessionId") == self.session]

    def errors(self):
        """Errors of scripts and what they wrote as an error."""
        found = []
        for e in self.chrome.events:
            if e.get("sessionId") != self.session:
                continue
            if e.get("method") == "Runtime.exceptionThrown":
                detail = e["params"]["exceptionDetails"]
                found.append(detail.get("exception", {}).get("description") or detail["text"])
            elif e.get("method") == "Runtime.consoleAPICalled" and e["params"]["type"] == "error":
                found.append(" ".join(str(a.get("value", a.get("description", ""))) for a in e["params"]["args"]))
        return found

    def close(self):
        self.chrome.order("Target.closeTarget", targetId=self.target)
