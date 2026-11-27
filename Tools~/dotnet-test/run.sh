#!/usr/bin/env bash
# Builds Runtime + Tests/Editor with dotnet (CoreCLR, Linux) and runs the EditMode tests outside Unity.
#   bash Tools~/dotnet-test/run.sh                                  # everything (~5.5 min)
#   bash Tools~/dotnet-test/run.sh --filter "Name~nature"           # only test cases whose name contains "nature"
# Unity's Test Runner stays the authority (Mono); this is a fast Linux check.
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(cd "$HERE/../.." && pwd)"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
cd "$HERE"
dotnet build 2>&1 | grep -E " error |Build succeeded|Build FAILED" | sort -u
mkdir -p Packages bin/Debug/net8.0/Packages
ln -sfn "$ROOT" Packages/com.pixelfx.unity
ln -sfn "$ROOT" bin/Debug/net8.0/Packages/com.pixelfx.unity
rm -f TestResults/r.trx
dotnet test --no-build --logger "trx;LogFileName=r.trx" "$@" 2>&1 | tail -5
python3 failures.py
