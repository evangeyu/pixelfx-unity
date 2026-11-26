#!/usr/bin/env python3
"""Fill a glibc pow map for Tools~/glibc-pow.mjs: python3 glibc_pow.py MAP.json WANT.json (Linux, glibc 2.28 or later).

Node 24's Math.pow is V8's use_std_math_pow path: NaN and (+-1)**(+-inf) give NaN, y == 2 is x * x, y == 0.5 is sqrt, the
rest is the C library's pow. On Linux that's glibc's, which is also what Mono's Math.Pow calls in Unity.
"""
import ctypes, json, math, os, struct, sys

libm = ctypes.CDLL("libm.so.6")
libm.pow.restype = ctypes.c_double
libm.pow.argtypes = [ctypes.c_double, ctypes.c_double]
path, want_path = sys.argv[1], sys.argv[2]
m = json.load(open(path)) if os.path.exists(path) else {}
want = json.load(open(want_path))
for k in want:
    x, y = struct.unpack("<dd", bytes.fromhex(k))
    if y != y or (math.isinf(y) and abs(x) == 1):
        r = float("nan")
    elif y == 2:
        r = x * x
    elif y == 0.5:
        r = float("inf") if math.isinf(x) else (math.sqrt(x + 0.0) if x + 0.0 >= 0 else float("nan"))
    else:
        r = libm.pow(x, y)
    m[k] = struct.pack("<d", r).hex()
json.dump(m, open(path, "w"))
print(f"{len(want)} new, {len(m)} in {path}")
