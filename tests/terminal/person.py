"""Whoever runs the checks, here a person sits in front of the terminal. On a build server nothing moves, and an AI agent gets words and no
drawings. The programs of the checks find that out from variables, so importing this takes the variables away."""
import os

AGENTS = ("AI_AGENT", "CLAUDECODE", "GEMINI_CLI", "CURSOR_AGENT", "CODEX_SANDBOX", "CODEX_CI", "CODEX_THREAD_ID", "COPILOT_CLI", "AUGMENT_AGENT", "OPENCODE")

for name in ("CI", *AGENTS):
    os.environ.pop(name, None)
