// A module load hook (registered by glibc-pow.mjs): rewrites `a ** b` into `Math.pow(a, b)` in the pixelfx sources, so
// the exponent operator goes through the patched Math.pow too. Node 22's `**` is V8's own pow, which differs from glibc's
// (and Node 24's, and Mono's Math.Pow) in the last bit for about one input in ten when the exponent isn't 2.
// Only the ` ** ` form with spaces is rewritten (the one the sources use); the operands are a parenthesised group, a
// call, a member chain or a number, as they are in every use in src/.
const OPEN = { ")": "(", "]": "[" };
const CLOSE = { "(": ")", "[": "]" };
const word = (c) => /[A-Za-z0-9_$.]/.test(c);

function leftStart(s, i) {
  // i: index just before the operator's leading space
  let j = i;
  while (j >= 0 && s[j] === " ") j--;
  for (;;) {
    if (s[j] === ")" || s[j] === "]") {
      let depth = 0;
      for (; j >= 0; j--) {
        if (s[j] === ")" || s[j] === "]") depth++;
        else if (s[j] === "(" || s[j] === "[") depth--;
        if (depth === 0) break;
      }
      j--;
      if (j >= 0 && (word(s[j]) || s[j] === ")" || s[j] === "]")) continue; // a call or an index: keep going left
      return j + 1;
    }
    while (j >= 0 && word(s[j])) j--;
    if (j >= 0 && (s[j] === ")" || s[j] === "]") && s[j + 1] === ".") continue;
    return j + 1;
  }
}

function rightEnd(s, i) {
  // i: index just after the operator's trailing space
  let j = i;
  while (s[j] === " ") j++;
  if (s[j] === "-" || s[j] === "+") j++;
  for (;;) {
    if (s[j] === "(" || s[j] === "[") {
      let depth = 0;
      for (; j < s.length; j++) {
        if (s[j] === "(" || s[j] === "[") depth++;
        else if (s[j] === ")" || s[j] === "]") depth--;
        if (depth === 0) break;
      }
      j++;
      if (s[j] === "." || s[j] === "(" || s[j] === "[") continue;
      return j;
    }
    while (j < s.length && word(s[j])) j++;
    if (s[j] === "(" || s[j] === "[") continue;
    return j;
  }
}

export function rewrite(src) {
  let s = src, k;
  // innermost-right first: ** is right-associative, so rewrite from the last occurrence back
  while ((k = s.lastIndexOf(" ** ")) >= 0) {
    const a = leftStart(s, k - 1), b = rightEnd(s, k + 4);
    s = s.slice(0, a) + "Math.pow(" + s.slice(a, k) + ", " + s.slice(k + 4, b) + ")" + s.slice(b);
  }
  return s;
}

export async function load(url, context, next) {
  const r = await next(url, context);
  const path = url.split("?")[0];
  if (path.includes("/src/") && path.endsWith(".js") && r.source) {
    const src = String(r.source);
    if (src.includes(" ** ")) return { ...r, source: rewrite(src) };
  }
  return r;
}
