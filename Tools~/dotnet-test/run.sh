#!/usr/bin/env bash
# Builds Runtime + Tests/Editor with dotnet (CoreCLR, Linux) and runs the EditMode tests outside Unity.
#   bash Tools~/dotnet-test/run.sh                                  # everything (4 NUnit workers by default)
#   PFX_TEST_WORKERS=1 bash Tools~/dotnet-test/run.sh                 # reproduce a run serially
#   bash Tools~/dotnet-test/run.sh --filter "Name~nature"           # only test cases whose name contains "nature"
# Explicit tests (run only when named alone in --filter):
#   PFX_SHEET=ice/frost-bolt [PFX_SHEET_ALL=1] [PFX_SHEET_ZOOM=4] [PFX_SHEET_OUT=dir] ... --filter Name=Sheet   # contact sheets
#   [PFX_FREEZE=missing|all|<ids,categories>] [PFX_GOLDEN_OUT=dir] ... --filter Name=Freeze                    # golden data
#   [PFX_FREEZE=all] ... --filter Name=FreezeBakes      # golden bakes of BakeTests' entries that have none
#   ... --filter Name=WriteCatalog                       # Documentation~/CATALOG.md
# Unity's Test Runner stays the authority (Mono); this is a fast Linux check.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(cd "$HERE/../.." && pwd)"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
workers="${PFX_TEST_WORKERS:-4}"
if [[ ! "$workers" =~ ^[1-9][0-9]*$ ]]; then
    echo 'PFX_TEST_WORKERS must be a positive integer.' >&2
    exit 2
fi

test_args=()
while (($#)) && [[ "$1" != -- ]]; do
    test_args+=("$1")
    shift
done
if (($#)); then shift; fi

cd "$HERE"
dotnet build --nologo --verbosity quiet
mkdir -p Packages bin/Debug/net8.0/Packages
ln -sfn "$ROOT" Packages/com.pixelfx.unity
ln -sfn "$ROOT" bin/Debug/net8.0/Packages/com.pixelfx.unity
rm -f TestResults/r.trx
status=0
dotnet test --no-build --logger "trx;LogFileName=r.trx" "${test_args[@]}" -- "$@" "NUnit.NumberOfTestWorkers=$workers" 2>&1 | tail -5 || status=$?
if [[ -f TestResults/r.trx ]]; then
    python3 failures.py
fi
exit "$status"
