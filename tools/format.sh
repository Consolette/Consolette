#!/bin/sh
# Formats all code by the rules in .editorconfig.
#   tools/format.sh           repairs the files
#   tools/format.sh --check   only looks; exit code 0 = everything is formatted (used by tools/check.sh and GitHub)
set -eu
cd "$(dirname "$0")/.."
if [ "${1:-}" = "--check" ]; then
  if dotnet format Consolette.slnx --severity warn --no-restore --verify-no-changes &&
     dotnet format whitespace samples/Consolette.Web --folder --verify-no-changes &&
     dotnet format whitespace samples/Programs --folder --verify-no-changes; then exit 0; fi
  echo "The code is not formatted. Run tools/format.sh and commit again."
  exit 1
fi
dotnet restore Consolette.slnx -v q
dotnet format Consolette.slnx --severity warn --no-restore
# The program of the website is not in the solution, because it needs an extra part of .NET to build.
dotnet format whitespace samples/Consolette.Web --folder
# Every program to copy is a file of its own.
dotnet format whitespace samples/Programs --folder
