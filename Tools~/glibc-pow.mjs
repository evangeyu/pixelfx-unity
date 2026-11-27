// node --import Tools~/glibc-pow.mjs ...: Math.pow answered from POWMAP (glibc pow results, which is what Node 24's
// std::pow gives on Linux); calls not in the map are recorded in POWWANT and fall back to V8's own. Run through node24.sh.
// It also registers pow-op.mjs, which turns `a ** b` in the pixelfx sources into Math.pow(a, b) (Node 22's ** is V8's pow).
import { readFileSync, writeFileSync, existsSync } from "node:fs";
import { register } from "node:module";
register("./pow-op.mjs", import.meta.url);
const MAP = process.env.POWMAP, WANT = process.env.POWWANT;
const map = MAP && existsSync(MAP) ? JSON.parse(readFileSync(MAP, "utf8")) : {};
const want = new Set(), b = Buffer.alloc(16), orig = Math.pow;
const pow = (x, y) => {
  b.writeDoubleLE(x, 0); b.writeDoubleLE(y, 8);
  const k = b.toString("hex"), v = map[k];
  if (v !== undefined) return Buffer.from(v, "hex").readDoubleLE(0);
  want.add(k);
  return orig(x, y);
};
Math.pow = pow;
process.on("exit", () => { if (WANT) writeFileSync(WANT, JSON.stringify([...want])); });
