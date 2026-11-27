#!/usr/bin/env bash
# Run a node script with Math.pow as Node 24 has it on Linux (glibc's pow), from any Node: Node 22 and older use V8's
# own pow, which differs in the last bit now and then (enough to move a dithered or blended pixel).
#   Tools~/node24.sh Tools~/ref.mjs impacts/hit-spark
#   Tools~/node24.sh ../hgame/hgame_proj_cli/tools/pixelfx/bake.mjs --config ...
# It runs the script until every pow it makes is in the map (.parity/glibc-pow.json), filled by glibc_pow.py.
# `a ** b` in the pixelfx sources is rewritten to Math.pow(a, b) on the way in (pow-op.mjs), so it is answered the same way.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
export POWMAP="${POWMAP:-$HERE/../.parity/glibc-pow.json}" POWWANT="$HERE/../.parity/glibc-pow.want.json"
mkdir -p "$(dirname "$POWMAP")"
if [ "$(node -p 'process.versions.node.split(".")[0]')" -ge 24 ]; then exec node "$@"; fi
for i in 1 2 3 4 5 6; do
  node --import "$HERE/glibc-pow.mjs" "$@"
  n=$(python3 -c "import json;print(len(json.load(open('$POWWANT'))))")
  [ "$n" = 0 ] && exit 0
  python3 "$HERE/glibc_pow.py" "$POWMAP" "$POWWANT" >/dev/null
  echo "(node24.sh: $n new pow calls; running again)" >&2
done
echo "node24.sh: pow calls still missing after 6 runs" >&2
exit 1
