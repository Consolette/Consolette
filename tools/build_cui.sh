#!/bin/sh
# Builds the command "cui" for one system and packs it as in a release: tools/build_cui.sh osx-arm64 0.2.0 --try
# The file is artifacts/cui-<system>.tar.gz, for Windows a .zip. With --try the program has to work first, so only on its own system.
set -eu
cd "$(dirname "$0")/.."
rid=$1 version=$2 out=artifacts/native/$1
rm -rf "$out"
dotnet publish src/Consolette.Cli -c Release -r "$rid" -p:Version="$version" -o "$out"
if [ "${3:-}" = --try ]; then
  said=$("$out/cui" --version | tr -d '\r')
  [ "$said" = "$version" ] || { echo "build_cui: this is version $said and not $version"; exit 1; }
  printf 'name,load\napi,41\ndb,77\n' | "$out/cui" table --style Rounded
  "$out/cui" chart api=41 db=77 --style Gradient --color always
fi
cp README.md LICENSE THIRD-PARTY.md "$out/"
case $rid in
  win-*) rm -f "artifacts/cui-$rid.zip" && cd "$out" && 7z a -tzip "../../cui-$rid.zip" cui.exe README.md LICENSE THIRD-PARTY.md ;;
  *) COPYFILE_DISABLE=1 tar -czf "artifacts/cui-$rid.tar.gz" -C "$out" cui README.md LICENSE THIRD-PARTY.md ;; # no "._cui" from macOS
esac
