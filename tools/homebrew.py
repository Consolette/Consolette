#!/usr/bin/env python3
"""Prints the Homebrew formula for one version of the command "cui".

usage: python3 tools/homebrew.py 0.2.0 checksums.txt [address of the files] > Formula/cui.rb

checksums.txt is the file of the release. Without an address the files are those of the release on GitHub. The release writes
the formula into https://github.com/Consolette/homebrew-tap, so nobody changes it by hand.
"""
import re, sys

REPOSITORY = "https://github.com/Consolette/Consolette"
# What Homebrew calls a system and a processor, and the file for it.
SYSTEMS = {"macos": {"arm": "osx-arm64", "intel": "osx-x64"}, "linux": {"arm": "linux-arm64", "intel": "linux-x64"}}


def formula(version, checksums, address=None):
    if not re.fullmatch(r"\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?", version):
        raise SystemExit(f"homebrew: {version} is not a version like 0.2.0")
    address = (address or f"{REPOSITORY}/releases/download/v{version}").rstrip("/")
    sums = {name.lstrip("*"): value for value, name in (line.split() for line in checksums.splitlines() if line.strip())}
    systems = ""
    for system, processors in SYSTEMS.items():
        systems += f"  on_{system} do\n"
        for processor, rid in processors.items():
            file = f"cui-{rid}.tar.gz"
            if not re.fullmatch("[0-9a-f]{64}", sums.get(file, "")):
                raise SystemExit(f"homebrew: no checksum for {file}")
            systems += f'    on_{processor} do\n      url "{address}/{file}"\n      sha256 "{sums[file]}"\n    end\n'
            systems += "\n" if processor == "arm" else ""
        systems += "  end\n\n"
    return f'''# Written by the release of {REPOSITORY}. Changes by hand are lost.
class Cui < Formula
  desc "Tables, charts, questions and progress for shell scripts"
  homepage "https://consolette.github.io/Consolette/shells.html"
  version "{version}"
  license "MIT"

{systems}  def install
    bin.install "cui"
  end

  def caveats
    <<~EOS
      One line switches on Tab completion and the functions, in ~/.zshrc:
        eval "$(cui init zsh)"
      For bash, fish and PowerShell see "cui init --help".
    EOS
  end

  test do
    assert_equal version.to_s, shell_output("#{{bin}}/cui --version").strip
    assert_match "Durham", pipe_output("#{{bin}}/cui table", "town,load\\nLeeds,41\\nDurham,12\\n", 0)
  end
end
'''


if __name__ == "__main__":
    if len(sys.argv) not in (3, 4):
        raise SystemExit(__doc__)
    with open(sys.argv[2], encoding="utf-8") as sums:
        print(formula(sys.argv[1], sums.read(), *sys.argv[3:]), end="")
