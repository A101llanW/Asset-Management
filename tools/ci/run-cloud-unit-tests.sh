#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
cd "$ROOT"

export LC_ALL="${LC_ALL:-en_US.UTF-8}"
export LANG="${LANG:-en_US.UTF-8}"
export PATH="${PATH:-}${PATH:+:}$HOME/.dotnet"

for proj in \
  tests/AssetManagement.Tests/AssetManagement.Tests.csproj \
  tests/AssetManagement.PerformanceTests/AssetManagement.PerformanceTests.csproj \
  tests/AssetManagement.Net11.VerificationTests/AssetManagement.Net11.VerificationTests.csproj
do
  dotnet test "$proj" -c Release --logger "console;verbosity=normal"
done