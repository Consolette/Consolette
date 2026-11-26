#!/bin/sh
# Exit code 0 when GitHub finished the run of this commit on branch "try" and every job is green.
# 1 = red, 2 = not finished or not started yet.
sha=$1
run=$(gh run list --workflow build.yml --branch try --commit "$sha" --limit 1 --json databaseId,status \
      --jq '.[0] | select(. != null) | "\(.databaseId) \(.status)"' 2>/dev/null)
[ -n "$run" ] || exit 2
id=${run%% *}
[ "${run#* }" = "completed" ] || exit 2
# The run itself is always "success" on try, so look at the jobs and their steps.
red=$(gh run view "$id" --json jobs --jq '[.jobs[] | select(.conclusion != "success" or any(.steps[]; .conclusion == "failure" or .conclusion == "cancelled")) | .name] | join(", ")') || exit 1
jobs=$(gh run view "$id" --json jobs --jq '.jobs | length') || exit 1
if [ -n "$red" ] || [ "$jobs" -lt 2 ]; then
  echo "GitHub: RED in $red (run $id)"
  gh run view "$id" --log-failed 2>/dev/null | grep -E "FAIL|Failed |error|Assert" | cut -c1-240 | head -30
  exit 1
fi
echo "GitHub: all $jobs jobs green (run $id)"
