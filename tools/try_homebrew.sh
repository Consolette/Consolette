#!/bin/sh
# Installs "cui" with Homebrew, but from a folder with the files of a release and not from GitHub: tools/try_homebrew.sh 0.2.0 files
# It is for the computers of GitHub: the program stays installed.
set -eu
version=$1 files=$(cd "$2" && pwd)
cd "$(dirname "$0")/.."
command -v brew > /dev/null || eval "$(/home/linuxbrew/.linuxbrew/bin/brew shellenv)" # GitHub does not add it to the path on Linux
export HOMEBREW_NO_AUTO_UPDATE=1 HOMEBREW_NO_INSTALL_CLEANUP=1 HOMEBREW_NO_ANALYTICS=1
sums=$(mktemp)
(cd "$files" && shasum -a 256 cui-*) > "$sums"
brew tap-new --no-git consolette/tap
formula=$(brew --repository consolette/tap)/Formula/cui.rb
mkdir -p "$(dirname "$formula")"
python3 tools/homebrew.py "$version" "$sums" "file://$files" > "$formula"
cat "$formula"
brew install consolette/tap/cui
said=$("$(brew --prefix)/bin/cui" --version)
[ "$said" = "$version" ] || { echo "try_homebrew: Homebrew installed version $said and not $version"; exit 1; }
brew test consolette/tap/cui
brew style consolette/tap/cui
