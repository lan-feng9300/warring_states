#!/usr/bin/env sh
set -eu
here=$(CDPATH='' cd -- "$(dirname -- "$0")" && pwd)
exec dotnet run --project "$here/FieldBattle.Cli.csproj" --configuration Release -- "$@"
