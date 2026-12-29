#!/bin/sh
# Makes a release: tools/release.sh           the next version, chosen by what has changed
#                  tools/release.sh 1.0.0     this version
# It shows the notes and asks first. Then it writes CHANGELOG.md, sends the commit to main through tools/ship.sh
# and sets the tag. The tag starts .github/workflows/release.yml, which builds the files, publishes the release and
# sends the packages to nuget.org.
set -u
root=$(git rev-parse --show-toplevel) || exit 1
cd "$root" || exit 1
stop() { echo "release: $1"; exit 1; }
[ "$(git rev-parse --abbrev-ref HEAD)" = "main" ] || stop "you are not on main"
[ -z "$(git status --porcelain --untracked-files=no)" ] || stop "there are changes without a commit"
git fetch --quiet --tags origin main || stop "GitHub does not answer"
[ "$(git rev-parse HEAD)" = "$(git rev-parse origin/main)" ] || stop "main is not the same as on GitHub, pull or run tools/ship.sh first"
[ -n "$(gh variable get NUGET_USER 2> /dev/null)" ] || stop "GitHub does not know who sends the packages to nuget.org, see \"A release\" in CONTRIBUTING.md"
version=${1:-$(python3 tools/release_notes.py --next)} || exit 1
version=${version#v}
git rev-parse --quiet --verify "refs/tags/v$version" > /dev/null && stop "v$version exists already"

echo "Version $version"
echo
python3 tools/release_notes.py || exit 1
echo
echo "It goes to GitHub and to nuget.org. A version on nuget.org can be hidden, but never deleted or replaced."
printf 'Publish it? [y/N] '
read -r answer
case $answer in [yY]|[yY][eE][sS]) ;; *) stop "nothing was changed" ;; esac

python3 tools/release_notes.py --release "$version" || exit 1
git add CHANGELOG.md Directory.Build.props
printf 'chore(release): publish version %s\n\n- write the changes into CHANGELOG.md\n- set the version of the packages\n' "$version" | git commit --quiet -F - || stop "the commit was refused, see above"
tools/ship.sh || stop "the commit is on this computer only. When main is green: git tag v$version && git push origin v$version"
git tag -a "v$version" -m "Version $version" && git push origin "v$version" || exit 1
echo "release: v$version is on its way, look at $(git config --get remote.origin.url | sed 's/\.git$//')/actions"
