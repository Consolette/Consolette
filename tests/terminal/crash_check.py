#!/usr/bin/env python3
"""Checks UI.CatchErrors in a real pseudo-terminal: an error that nobody catches is shown, and the terminal is given back.

usage: python3 tests/terminal/crash_check.py [--show]

  1. in the middle of a program, in a progress, in another thread and in a full screen the error is on the screen, below what was
     there, the exit code is 1, the cursor is visible and the settings are the same as before;
  2. a cancelled question ends the program with the code 130 and without an error;
  3. a look of the program that fails itself does not hide the error;
  4. an answer from a pipe that is wrong or missing is one message without the type of the error and the place in the code.
Needs a finished Release build of src/Consolette. Works on macOS and Linux.
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import input_check as ic
from input_check import CTRL_C
from live_check import LiveTool

ic.PROGRAM = '''using Consolette;
UI.CatchErrors(error => error.Hide("Shop.Generated"));
UI.Ok("The shop is open");
switch (args[0])
{
    case "plain": Shop.Cart.Pay(); break;
    case "bar": UI.Progress("Work", 100, task => { task.Advance(50); Thread.Sleep(400); Shop.Cart.Pay(); }); break;
    case "thread": UI.Progress("Work", 100, task => { task.Advance(50); Thread.Sleep(400); new Thread(Shop.Cart.Pay).Start(); Thread.Sleep(8000); }); break;
    case "screen": UI.FullScreen(screen => { screen.Show("a picture"); Thread.Sleep(400); Shop.Cart.Pay(); }); break;
    case "screen-thread": UI.FullScreen(screen => { screen.Show("a picture"); Thread.Sleep(400); new Thread(Shop.Cart.Pay).Start(); screen.ReadKey(); }); break;
    case "question-thread": new Thread(() => { Thread.Sleep(600); Shop.Cart.Pay(); }).Start(); UI.Ask("Name"); break;
    case "task": await Task.Run(Shop.Cart.Pay); break;
    case "ask": UI.Ask("Name"); break;
    case "ask-number": UI.Ask<int>("Number"); break;
    case "look": UI.CatchErrors(_ => throw new FormatException("the look")); Shop.Cart.Pay(); break;
}

namespace Shop
{
    static class Cart { public static void Pay() => Generated.Client.Call(() => throw new InvalidOperationException("The bank said no")); }
}

namespace Shop.Generated
{
    static class Client { public static void Call(Action call) => call(); }
}
'''


def cases(app):
    def crash(mode, *more, need="The shop is open"):
        def run():
            t = LiveTool(app, mode, need=need, rows=30, cols=90)
            t.end()
            text = "\n".join(t.lines())
            return t.problems(
                (t.process.returncode == 1, f"the exit code is {t.process.returncode}"),
                ("The bank said no" in text, "the error is not on the screen"),
                (text.count("\n✗ The bank said no") <= 1, "the error is there twice"),
                ("Unhandled exception" not in text, "the text of .NET is there too"),
                ("The shop is open" in text and text.index("The shop is open") < text.index("The bank") if "The bank" in text else False, "the lines before it are gone"),
                (t.screen.x == 0, f"the prompt of the shell would stand in column {t.screen.x}"),
                *[(check(t, text), why) for check, why in more])
        return run

    def a_cancelled_question_ends_without_an_error():
        t = LiveTool(app, "ask", need="? Name", rows=20, cols=90)
        t.keys("ab", CTRL_C)
        t.end()
        text = "\n".join(t.lines())
        return t.problems((t.process.returncode == 130, f"the exit code is {t.process.returncode}"), (t.lines() == ["✓ The shop is open", "✗ Name  cancelled"], "a cancelled question is shown as an error"))

    def answer_of_a_pipe(stdin, message):
        def run():
            t = LiveTool(app, "ask-number", stdin=stdin, need="Number", rows=20, cols=130, env={"CI": "true"})
            t.end()
            return t.problems((t.process.returncode == 1, f"the exit code is {t.process.returncode}"), (t.lines() == ["✓ The shop is open", message], "not only the message is there"))
        run.__name__ = "a_wrong_answer_of_a_pipe_is_one_line" if stdin else "a_missing_answer_of_a_pipe_is_one_line"
        return run

    crashes = {
        "in the middle of a program": crash("plain", (lambda t, text: "Shop.Generated" not in text, "the hidden part is shown")),
        "in a progress": crash("bar", need="Work"),
        "in another thread, below a progress": crash("thread", need="Work"),
        "in a full screen": crash("screen", (lambda t, text: "a picture" not in text, "the full screen stays"), need="a picture"),
        "in another thread, in a full screen": crash("screen-thread", (lambda t, text: "a picture" not in text, "the full screen stays"), need="a picture"),
        "in another thread, below a question": crash("question-thread", need="? Name"),
        "in a task": crash("task"),
        "with a look that fails": crash("look"),
    }
    for name, run in crashes.items():
        run.__name__ = "an_error_" + name.replace(",", "").replace(" ", "_")
    return [*crashes.values(), a_cancelled_question_ends_without_an_error,
            answer_of_a_pipe("abc\n", '✗ The answer "abc" to "Number" is not possible. Please type a whole number'),
            answer_of_a_pipe("", '✗ "Number" needs an answer, but there is no terminal. Send the answers through a pipe, one line for each question.')]


ic.cases = cases

if __name__ == "__main__":
    ic.main()
