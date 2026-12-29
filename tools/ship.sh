#!/bin/sh
# The only way to main: 1. push to branch "try", 2. wait for GitHub (Linux and Windows),
# 3. push the same commit to main only when every job is green.
set -u
root=$(git rev-parse --show-toplevel) || exit 1
cd "$root" || exit 1
[ "$(git config core.hooksPath)" = ".githooks" ] || { echo "ship: run first: git config core.hooksPath .githooks"; exit 1; }
[ "$(git rev-parse --abbrev-ref HEAD)" = "main" ] || { echo "ship: you are not on main"; exit 1; }
sha=$(git rev-parse HEAD)
git push --quiet origin "+HEAD:refs/heads/try" || exit 1
echo "ship: $sha is on try, waiting for GitHub (about 20 minutes)"
tries=0
while :; do
  "$root/tools/ci_green.sh" "$sha"
  code=$?
  [ $code -eq 0 ] && break
  [ $code -eq 1 ] && { echo "ship: STOPPED, main was not touched. Repair the cause, commit, run tools/ship.sh again."; exit 1; }
  tries=$((tries + 1))
  [ $tries -ge 240 ] && { echo "ship: no result after 40 minutes, main was not touched. Look with: gh run list"; exit 1; }
  sleep "${SHIP_WAIT:-10}"
done
# Not HEAD: somebody can commit while GitHub works, and nobody has tested that commit yet.
git push origin "$sha:refs/heads/main" && echo "ship: DONE, $sha is on main"
