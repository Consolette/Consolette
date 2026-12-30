#!/bin/sh
# Installs the command "cui" for macOS and Linux:
#   curl -fsSL https://github.com/Consolette/Consolette/releases/latest/download/install.sh | sh
# It goes to ~/.local/bin, or to the folder in CUI_DIR. CUI_VERSION=v0.1.0 takes that version.
# Nothing else on the computer is changed.
set -eu

main() {
  dir=${CUI_DIR:-$HOME/.local/bin}
  version=${CUI_VERSION:-latest}
  if [ "$version" = latest ]; then path=latest/download; else path=download/$version; fi
  from=${CUI_FROM:-https://github.com/Consolette/Consolette/releases/$path}

  case $(uname -s) in
    Darwin) os=osx ;;
    Linux) os=linux
      if ldd --version 2>&1 | grep -qi musl; then fail "There is no program for this Linux (musl, for example Alpine) yet. Build it from the source, see docs/SHELLS.md."; fi ;;
    *) fail "This script is for macOS and Linux. For Windows see install.ps1." ;;
  esac
  case $(uname -m) in
    arm64 | aarch64) arch=arm64 ;;
    x86_64 | amd64) arch=x64 ;;
    *) fail "There is no program for $(uname -m)." ;;
  esac
  # A shell that runs translated on an Apple chip says x86_64.
  if [ "$os-$arch" = osx-x64 ] && [ "$(sysctl -n sysctl.proc_translated 2>/dev/null || echo 0)" = 1 ]; then arch=arm64; fi
  file=cui-$os-$arch.tar.gz

  tmp=$(mktemp -d)
  trap 'rm -rf "$tmp"' EXIT
  echo "Loading $file ($version) ..."
  load "$from/$file" "$tmp/$file"
  load "$from/checksums.txt" "$tmp/checksums.txt"

  want=$(awk -v f="$file" '$2 == f || $2 == "*" f { print $1 }' "$tmp/checksums.txt")
  if command -v sha256sum >/dev/null 2>&1; then have=$(sha256sum "$tmp/$file"); else have=$(shasum -a 256 "$tmp/$file"); fi
  [ -n "$want" ] && [ "$want" = "${have%% *}" ] || fail "The file is damaged: its checksum is wrong. Nothing was installed."

  tar -xzf "$tmp/$file" -C "$tmp" cui
  mkdir -p "$dir"
  mv -f "$tmp/cui" "$dir/cui"
  chmod 755 "$dir/cui"
  "$dir/cui" ok "cui $("$dir/cui" --version) is in $dir"

  case ":$PATH:" in
    *":$dir:"*) ;;
    *) echo "Add this folder to your PATH:  export PATH=\"$dir:\$PATH\"" ;;
  esac
  # In a container SHELL is often not set, and "set -u" would end the script here.
  shell=${SHELL:-sh}
  case ${shell##*/} in
    zsh) echo "Tab completion and functions, in ~/.zshrc:  eval \"\$(cui init zsh)\"" ;;
    fish) echo "Tab completion and functions, in ~/.config/fish/config.fish:  cui init fish | source" ;;
    *) echo "Tab completion and functions, in ~/.bashrc:  eval \"\$(cui init bash)\"" ;;
  esac
}

load() {
  if command -v curl >/dev/null 2>&1; then curl -fsSL "$1" -o "$2" || fail "Could not load $1"
  elif command -v wget >/dev/null 2>&1; then wget -q "$1" -O "$2" || fail "Could not load $1"
  else fail "This needs curl or wget."
  fi
}

fail() {
  echo "$1" >&2
  exit 1
}

# In a function, so that a download that stops in the middle runs nothing.
main
