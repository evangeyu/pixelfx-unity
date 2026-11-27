# Porting pixelfx from JS to C#, and writing effects in C#

Since M4 the JS is gone from the workflow: every effect is kept by frozen golden data, and new effects are written in C#
(see "Writing a new effect in C#"). The rules below still hold for both: the ported code keeps the JS's numbers until M5
(hgame `tools/pixelfx/MIGRATION.md`), and a new effect follows the same shape.

The port is **line for line**: same names, same order, same expressions as the JS in a pixelfx checkout
(`src/core/*.js`, `src/fx/<cat>/<name>.js`). That keeps upstream diffs easy to apply and gives identical pixels.
The GDScript port in pixelfx-godot already solved most of the JS-to-typed-language problems; read its
`godot/docs/PORTING.md` too, and when in doubt port the *structure* from the `.gd` file and the *truth* from the `.js`.

Status of the core: see the table at the end. Stage: M4, no JS (see hgame `tools/pixelfx/MIGRATION.md`).

## Checking

- `GoldenTests`: every effect against `Tests/Golden/fx/<id>.json` and `.png` (`Runtime/Bake/Golden.cs` writes them). Every
  frame of every variant (default, flip, angle, pal4, recolor, seed7, light, stop for loops) must hash the same, color and
  light, and draw the same random numbers (count and xor of every `Rng.next()`); 16 frames of the default variant must equal
  the PNG pixel for pixel, else a diff image goes to `Temp/pixelfx-golden/<id>.diff.png` (golden, now, the difference; color,
  then light). The first frame that differs is reported, with what differs: a wrong random count points at the simulation,
  a wrong color with the right count at the drawing. The act timing (windup, recovery, hits, poses) is checked too.
- The golden data of the 244 ported effects was frozen from the JS (Node 24, `Tools~/ref.mjs`, removed in M4); the C# freezer
  writes the very same files, byte for byte. `EveryEffectIsFrozen` fails while a registered effect has none.
- `Tests/Fixtures/core.json`: core values and painter and rig hashes recorded from the JS core, frozen.
- In Unity: Window > General > Test Runner > EditMode > `PixelFx.Tests.Editor`. The package must be listed under
  `"testables"` in the host project's `Packages/manifest.json`.
- Exact equality is the rule. `Math.Atan2/Sqrt` match Node 24 on Linux; `sin`, `cos`, `tan`, `pow`, `exp`, `acos`,
  `asin`, `atan`, `cbrt`, and `log` use the bit-exact `Px` twins (V8's fdlibm / `use_std_math_pow`). The ease test alone
  allows the last bit. The golden data is exact on Linux (glibc); on Windows and macOS a pow-heavy effect may differ by a
  pixel (`pow` falls back to the C library's), so check golden tests on Linux.
- Outside Unity on Linux, `bash Tools~/dotnet-test/run.sh` (supports `--filter "Name~..."`) compiles `Runtime` and
  `Tests/Editor` under C# 9 / CoreCLR. Unity's Test Runner on Mono remains the authority. Its header lists the explicit
  runs: contact sheets (`Name=Sheet`), freezing (`Name=Freeze`, `Name=FreezeBakes`), the catalog (`Name=WriteCatalog`).

## File shape

```csharp
// <the JS file's header comment, kept>
// port-of: src/fx/<cat>/<name>.js@<git hash-object of that file>
using static PixelFx.Px;
```

Every file starts with its `port-of:` line (`git hash-object src/...js`). Upstream changes are found by comparing these.

## Names

- The core keeps the **JS names**, camelCase included: `clamp`, `lerp`, `seg`, `rand`, `rng`, `noise2`, `tileFbm`,
  `ease.outExpo`, `PAL.fire`, `RAMP.ice`, `fit`, `at`, `blend`, `mix`, `hex`, `WHITE`. With `using static PixelFx.Px;`
  an effect calls them unqualified, like the JS.
- Renamed because of C# keywords: `R.int(a, b)` is **`R.Int(a, b)`**. Locals named like keywords (`out`, `base`, `params`,
  `fixed`, `string`, `object`, `checked`, `lock`, `event`) get a trailing underscore (`out_`).

| JS | C# |
|---|---|
| `Math.round(x)` | `round(x)` (halves up, like JS). **Never `Math.Round`** (rounds halves to even). `roundi(x)` for an int |
| `Math.hypot(a, b[, c])` | `hypot(a, b[, c])` (V8's algorithm, bit-exact) |
| `Math.sign`, `Math.sin/cos/tan/pow/exp/acos/asin/atan/cbrt/log`, `Math.log2` | `sign`, `sin`, `cos`, `tan`, `pow`, `exp`, `acos`, `asin`, `atan`, `cbrt`, `log`, `log2` (V8 bit-exact) |
| `Math.floor/ceil/abs/min/max/sqrt/atan2` | `Math.Floor`, `Math.Ceiling`, ... on `double` |
| `TAU`, `Math.PI` | `TAU`, `PI` (or `Math.PI`) |
| `x \| 0` / `x >>> 0` / `Math.imul` | `i32(x)` / `u32(x)` / `imul(a, b)` |
| `hash(...)`, `rand(...)`, `rng(...)`, `new Rng(s)` | the same (1 to 6 numbers without allocation; more go through `params`) |
| `list.sort(cmp)` | `sort(list, cmp)`: V8's TimSort, same comparator calls in the same order. **Never `List.Sort`/`Array.Sort`** |
| `ease.x(t)` | `ease.x(t)`; by name: `ease.byName["outExpo"]` |
| `PAL.x`, `PAL[name]` | `PAL.x`, `PAL.byName[name]` |

## Numbers (each rule broke a port somewhere)

1. **Every JS number is a `double`.** Write `double` (or `var` from a double expression) for every value that is a number
   in JS, even when it looks whole. Use `int` only for indices, loop counters over whole counts, and colors.
2. **Integer division truncates in C#.** `i / 2` with two ints is wrong where JS gives 0.5. Make one side double
   (`i / 2.0`, `(double)i / n`).
3. **`%` on doubles is JS `%`** (truncated remainder). `((x % m) + m) % m` is `wrap(x, m)`.
4. **Keep the expression shape.** `a * b * c` is `(a * b) * c` on both sides. Don't simplify, factor, reorder or hoist
   floating point math: one ulp is a different pixel.
5. **Random draws stay in the same order and count.** C# evaluates operands and arguments left to right, like JS. Never
   reorder `R.range(...)` calls, and keep loop counts identical (a float loop bound stays a float comparison:
   `for (double o = 0; o < octaves; o++)`).
6. **Indices must be ints**: `R[(int)x]`, `R[(int)Math.Floor(t * n)]`. JS `arr[-1]` and out-of-range reads are
   `undefined`; here they throw. Guard them the way the JS behaves.
7. **Truthiness.** A number in a condition is `truthy(x)` (false for 0 and NaN). `a || b` as a value is
   `truthy(a) ? a : b`; for colors (0 means nothing) `c != 0 ? c : other`.
8. **No `float`, no Vector2/Vector3 for math.** They are 32-bit. JS `Float32Array` is the one place to use `float[]`
   (it rounds on store, and the effect relies on it).
9. **Know which `Math` functions V8 computes itself.** `Math.Atan2/Sqrt` match Node 24 on Linux. V8 computes the
   rest with its own fdlibm port (`sin`/`cos` also differ in the last bit on glibc 2.28+, Windows and macOS), and Node
   24's `use_std_math_pow` special-cases `y == 2` as `x * x` and `y == 0.5` as `sqrt` (where glibc 2.41 `libm.pow(x, 2)`
   can differ by 1 ulp). Use the `Px` twins: `sin`, `cos`, `tan`, `pow`, `exp`, `acos`, `asin`, `atan`, `cbrt`, `log`.
   A new effect uses them too (they give the same bits on every platform). Another function (`Math.Tanh`, ...) is fine
   in a new effect: its golden data is frozen from what it draws on Linux. `a ** b` is `pow(a, b)`. (M5 replaces the
   twins with `Math.*` and makes the golden comparison tolerant.)

## Colors

- A color is an `int` with the JS bits: `rgb()` and `hex()` give *signed* ints (opaque colors are negative).
- Frame buffers (`color`, `light`) are `int[]` holding the same bits as the JS `Uint32Array`s.
- When you read a pixel from a buffer and **compare it or use it as a key**, compare as `uint` (`(uint)C[i]`), as JS
  reads a `Uint32Array` unsigned (while `hex()` / `ramp()` values stored in regular arrays or compared against `Uint32Array` elements in JS differ in sign for opaque colors). `c >>> 24` is `alpha(c)` or `(int)((uint)c >> 24)`.

## Collections

| JS | C# |
|---|---|
| `Array.from({ length: n }, (_, i) => f(i))` | a `for` loop into a `new T[n]` |
| `arr.map(f)`, `filter`, `some`, `every`, `reduce` | a loop, or LINQ outside per-frame code |
| `push` / `pop` / `shift` / `splice(i, 1)` | `List<T>.Add` / `RemoveAt(Count - 1)` / `RemoveAt(0)` / `RemoveAt(i)` |
| `Map` | `Dictionary<K, V>` (enumeration order is not guaranteed: if the JS iterates a Map, keep a `List` of keys too) |
| `Float64Array` / `Float32Array` | `double[]` / `float[]` |
| `Uint8Array` / `Int8Array` / `Int16Array` / `Uint32Array` | `byte[]` / `sbyte[]` / `short[]` / `int[]` (see Colors) |
| records (`{ x, y, vx, vy, life }`) | a small class with the same field names |

## Painter: colors and alphas that may be functions

JS shapes take "a number or a function" for colors (`c`) and alphas (`a`, also `w` in `arc`). C# takes an `Ink`
(color) or an `Amount` (alpha, width). Plain values convert by themselves; a function is wrapped, because C# can't turn a
lambda into a struct:

| JS | C# |
|---|---|
| `p.circle(0, 0, 9, hex("#f40"))` | the same |
| `p.circle(0, 0, 9, (d) => at(R, 1 - d))` | `p.circle(0, 0, 9, colorFn(d => at(R, 1 - d)))` |
| `p.circle(0, 0, 9, c, (d, ang) => 1 - d)` | `p.circle(0, 0, 9, c, alphaFn((d, ang) => 1 - d))` |
| `p.arc(0, 0, 15, (u) => 6 * Math.sin(Math.PI * u), ...)` | `p.arc(0, 0, 15, alphaFn(u => 6 * Math.Sin(Math.PI * u)), ...)` |
| `p.shade(x0, y0, x1, y1, (x, y, out) => { ... })` | `p.shade(x0, y0, x1, y1, (x, y, out_) => { ...; return 0; })`: return a color, or 0 and set `out_.c/a/l/k` |
| `p.each(x0, y0, x1, y1, (lx, ly, sx, sy) => ...)` | the same lambda (`Action<double, double, int, int>`) |
| `p.get(x, y)` | `p.get(x, y)`, a `uint` (a Uint32Array read) |
| `p.sprite(rows, { "#": "#222034" }, x, y, { scale: 2 })` | `p.sprite(rows, new Dictionary<char, string> { ['#'] = "#222034" }, x, y, new SpriteOpts { scale = 2 })` |
| `p.text(s, x, y, c, { font: "big", outline: hex(...) })` | `p.text(s, x, y, c, new TextOpts { font = "big", outline = hex(...) })` |
| `crystal(p, ..., PAL.ice, { glint: 0.4 })` | `crystal(p, ..., PAL.ice, new CrystalOpts { glint = 0.4 })` |
| `fly(...)` returning `[x, y]` | a tuple: `var (x, y) = fly(...)` |
| point lists `[[x, y], ...]` | `double[]` points in a list or array (`new[] { new double[] { x, y }, ... }`) |
| `Object.create(p)` with `put`, `add`, `blendPx` or `glow` replaced (weather's `clip`) | a `Painter` subclass that copies `p`'s placement, shares its buffers and passes the writes on to `p` (`ClipPainter`). `put`, `add`, `blendPx` and `glow` are virtual for this; JS helpers handed the clipped painter (`sparkle`, `Particles.draw`) reach the replaced `glow`, and so do the C# ones |

A color function returns `int` (0: nothing), an alpha function `double`. Like JS, a one-argument function ignores the
second coordinate; a two-argument function called with one (line's `u`) gets `NaN` for the second (JS `undefined`).

## Effects

An effect is a class deriving from `Effect`: `meta` (a `Meta` with the JS fields: name, desc, tags, size, origin, duration,
loop, fps, bg, actor, options), `draw(p, t, o)` and, if the JS has one, `drawBack(p, t, o)`. A simulated effect keeps what
the JS `create(o)` closure captured as fields: `create(o)` sets them up, `update(dt, o)` steps, `draw`/`drawBack` get the
same `(p, t, o)` arguments. `createFx(new MyEffect(), o)` gives an `FxInstance` (one `Effect` object per instance). Simulated effects that keep `private double t;` must NOT shadow it with `double t` in `draw`/`drawBack` (name the parameter `double _` so `draw` reads the 120 Hz-accumulated `this.t`, matching JS's closure `t`).

Options are `Opts` (a `Dictionary<string, object>`, so a missing key is JS `undefined`):

| JS | C# |
|---|---|
| `o.radius` / `o.radius ?? 5` | `o.num("radius")` / `o.num("radius", 5)` |
| `if (o.flip)` | `if (o.flag("flip"))` |
| `hex(o.tint)` | `o.color("tint")` |
| `ramp(o.palette)`, `fit(o.palette, 9)` | `o.colors("palette")`, `fit(o.colors("palette"), 9)` |
| `o.mode === "ring"` | `o.str("mode") == "ring"` |

Simulation classes take numbers for colors: `ps.spawn(P.FIRE, ..., 0)`, `new Bit { c = hex("#88aaff") }`,
`new Particles(new ParticlesOpts { sparks = ramp(new[] { "#fff", "#fd4" }), ground = x => 20 })`.

## Acts, poses, moves

A pose is a `Pose`: a JS object kept as one, because `lerpPose` treats numbers and flags differently (`ghost: 1` carries
over to the next key, `ghost: true` doesn't). Numbers are stored as `double`, flags as `bool`, names as `string`; a
missing key or `null` is `undefined`.

| JS | C# |
|---|---|
| `{ crouch: 3, fx: 11, weapon: "sword", two: true }` | `Pose.of("crouch", 3, "fx", 11, "weapon", "sword", "two", true)` or `new Pose { ["crouch"] = 3, ... }` |
| `q.fx`, `q.sa ?? 0`, `if (q.toeB)` | `q.num("fx")` (NaN if undefined), `q.num("sa", 0)`, `q.flag("toeB")` |
| `{ ...STAND, ...q }` | `STAND.with(q)` |
| `export const act = { poses: [[t, pose, how], ...], hits: [...], target: { x: 66 } }` | `public override Act act => ACT;` with `new Act { poses = new List<Key> { new Key(t, pose, how) }, hits = ..., target = new TargetSpec { x = 66 } }` |
| a hit `{ t, stop, shake, amp, skin, at, target: false, push, straw, flash, shiver, y }` | `new Hit { ... }` (unset fields keep the JS defaults) |
| `export function actorAlpha(t, o)` | `public override double actorAlpha(double t, Opts o)` |
| `export const create = chain([{ fx: mod, t, x, ... }])` | a class deriving from `ChainEffect`, with `cues` returning `new Cue { fx = () => new Mod(), t = ..., x = ..., xAt = t => ... }` |
| `createAct(mod, o)` | `createAct(new MyEffect(), o)`; draw options are parameters: `draw(frame, body: false)` |

`posed()` caches renders by the pose's rounded fields, as the JS does, so a render depends on what was drawn before it in
the same process. Start each act you compare with `Rig.clearCache()` (ref.mjs gave each act a fresh process).

## Porting an effect

1. `Runtime/Fx/<Category>/<Name>.cs`, namespace `PixelFx.Effects`, a class deriving from `Effect` with
   `public const string ID = "<cat>/<name>"` (the JS file's path under `src/fx`), its `port-of:` line, `meta` copied
   from the JS (option numbers as `double`: `["seed"] = 4.0`). If the name is taken by a class in the category's
   lib (water's `Ripples`), the effect class gets an `Fx` suffix (`RipplesFx`, still `Ripples.cs`); the ID is unchanged. Helper types whose names collide across categories (e.g. `Drops`/`Drop` in water vs nature) are nested inside `<Cat>Lib` (`NatureLib.Drops`).
2. A line in `Runtime/Fx/Registry.cs`.
3. Until M4, `Tools~/ref.mjs` recorded the JS frames and the test compared them. Since M4 there is no JS reference: an
   upstream effect ported now (or an upstream change applied to a port) is checked by eye against the JS running in
   pixelfx's own gallery, through contact sheets, then frozen (`PFX_FREEZE=<id>`), like a new effect.
4. The effect bakes with `Baker.bake` / `PixelFx.Editor.BakeList.run` like any other.

Category helpers (`src/fx/<cat>/_lib.js`) go to `Runtime/Fx/<Cat>/<Cat>Lib.cs`, a static class used with
`using static PixelFx.Effects.<Cat>Lib;`. Port a helper with the first effect that uses it and list it in the file's
header ("Ported so far: ..."), so nothing untested goes in. JS objects that helpers pass around become small classes
(`Swing`, `Spike`, `ImpactsLib.Crack`); particles for `FireLib.looped` derive from `Looped`; extra fields an effect
hangs on a `Bit` go in `flag`, `aux` and `data` (and the explosions' molten `heat`, which their `rock()` reads).

## Baking

`Runtime/Bake/Baker.cs` is hgame's former `tools/pixelfx/bake.mjs` in C#: the same entry fields, the same frames
(`renderFrames`, `edgeFade`), trimming, dedupe, shelf packing, json (written by `Json.stringify` as JS writes it, numbers
included). `BakeTests` bakes hgame's bake_list entries and one more and compares the json text and the SHA-1 of each
sheet's RGBA bytes with `Tests/Golden/bake.json` (made by bake.mjs for the ported entries, which the C# baker matched byte
for byte; by the `FreezeBakes` test for entries added since). `Editor/BakeWriter.cs` writes the PNGs and json
(`BakeWriter.write`) and runs a whole `bake_list.json` (`BakeList.run`); an entry whose id isn't in `FxRegistry` fails.

## Check and preview (C# twins of check.mjs and render.mjs)

- `Runtime/Bake/Check.cs`: `Check.run(id, make, source)` applies `tools/check.mjs`'s rules (its `port-of:` line names the
  commit): meta fields, reserved option names, unseeded randomness (`new System.Random`, `UnityEngine.Random`, the clock, in the
  source), drawing past the canvas, a one-shot that doesn't end empty, a loop seam, a short palette, determinism,
  act errors (pose keys, hits inside the act, hand jumps, loop seams), slow frames (median > 4 ms, a note).
  Errors fail; notes warn. `CheckTests` runs it over every registered effect.
- `Runtime/Bake/Preview.cs`: `Preview.contactSheet` lays out frames rendered with `RenderOpts.shown` (backdrop, stock actor
  between back and front) like `render.mjs`'s contact.png; `RgbaImage` is a tiny RGBA canvas with the mini font.
- `Editor/FxTools.cs`: `check(ids)` + `summary(reports)`, `writeContactSheet(id, path, opts, all, zoom)` (`all`: every
  frame), `writeEntrySheet(bakeEntry, path)` (a bake_list entry as it will be baked, mirrored when it faces left), and
  `sourceOf(type)` (finds an effect's `.cs` for the unseeded check). Menus belong to the host project; hgame's are in
  `Assets/Editor/PixelFx/PixelFxBakeMenu.cs`.

- `Runtime/Bake/Golden.cs`: `Golden.freeze(id, make)` (the json and PNG), `Golden.render` (one variant, frame by frame).
  `FxTools.freezeGolden(ids, overwrite)` and `FxTools.unfrozen()` for the Editor (hgame: Tools/PixelFx/冻结新特效金标准).
- `Runtime/Bake/Catalog.cs`: `Documentation~/CATALOG.md`, the list of every effect (pixelfx's `tools/list.mjs`): grep it.

There is no C# `act.mjs`: look at an act through `writeContactSheet(..., all: true)`.

## Writing a new effect in C#

Same contract as pixelfx's `docs/AUTHORING.md`, same file shape as a port, minus the JS. `ice/frost-bolt` was the first.

1. `Runtime/Fx/<Category>/<Name>.cs`, `ID = "<cat>/<name>"`, no `port-of:` line (write `// new in C#, not in pixelfx`).
   Use `Rng`/`hash`/`cycle`/`burst` from the seed, never another random source; the `Px` math (`sin`, `cos`, `pow`, ...),
   not `Math.Sin`. Directional effects face right; ground effects stand on y = 0.
2. A line in `Registry.cs`.
3. Render, look, change: contact sheets via `FxTools.writeContactSheet` (hgame: menu Tools/PixelFx/预览烘焙清单), or
   `PFX_SHEET=<id> bash Tools~/dotnet-test/run.sh --filter Name=Sheet` on Linux. Change the worst thing each round; at
   least three rounds.
4. `CheckTests` (or hgame's menu Tools/PixelFx/检查已移植特效) until it passes without notes where possible.
5. Freeze its golden data once it looks right: hgame's menu Tools/PixelFx/冻结新特效金标准, or
   `bash Tools~/dotnet-test/run.sh --filter Name=Freeze`. From then on `GoldenTests` holds every pixel of it.
6. `bash Tools~/dotnet-test/run.sh --filter Name=WriteCatalog` (or the `WriteCatalog` test) to list it in `CATALOG.md`.
7. hgame: an entry in `tools/pixelfx/bake_list.json`, then the bake and prefab menus; add the entry to `BakeTests` and run
   `FreezeBakes`.

## Per-frame code

Effects run in the baker now, but may run live later: in `update`/`draw`, don't allocate where the JS doesn't (no LINQ,
no `new` lists per frame). Allocate in `create` and reuse. Lambdas passed to `shade`/`each`/`colorFn` are the JS shape and
are fine; hoist one into a field only when it captures nothing per call.

## Core status

| JS | C# | Tests |
|---|---|---|
| `math.js` | `Runtime/Core/Px.Math.cs`, `Px.Ease.cs`, `Rng.cs` | hash, rand, Rng, noise*, hypot, round, ease, exp, pow; sin, cos, acos, asin, atan, cbrt, tan and log against V8 |
| `color.js` | `Runtime/Core/Px.Color.cs` | fit, at, blend, mix, scale, luma, hex |
| V8 `Array.prototype.sort` | `Runtime/Core/Px.Sort.cs` | sort by key, shuffle |
| `painter.js` | `Runtime/Core/Painter.cs`, `Ink.cs` | 140 painter hashes (28 shapes x 5 placements) |
| `font.js` | `Runtime/Core/Font.cs` | text in the painter cases, textWidth |
| `shapes.js`, `particles.js` | `Runtime/Core/Px.Shapes.cs`, `Px.Particles.cs` | M1c (effect frames) |
| `sim.js` | `Runtime/Core/Sim.cs` | sparkle, flare, band, crystal in the painter cases; the classes in M1c |
| `fx.js` | `Runtime/Core/Frame.cs`, `Fx.cs` | composite rounding; createFx in M1c |
| `scene.js` | `Runtime/Core/Px.Scene.cs` | M1c |
| `actor.js`, `poses.js` | `Runtime/Core/Actor.cs`, `Pose.cs` | through the act tests |
| `rig.js` | `Runtime/Core/Rig.cs` | 14 rig poses (count, box, SHA-1 of xs, ys, color, src, ink) |
| `act.js` | `Runtime/Core/Act.cs` | lerpPose value kinds, an act played on and off the body; frame parity in M1c |
| `chain.js` | `Runtime/Core/Chain.cs` | through effects that use it (M2) |
| tools/lib/fxlib.mjs `renderFrames` | `Runtime/Bake/Render.cs` | through the bake tests |
| hgame `tools/pixelfx/bake.mjs` (removed in M4) | `Runtime/Bake/Baker.cs`, `Json.cs`, `Editor/BakeWriter.cs` | json text and sheet hashes of every bake_list entry and one more |
| effects | `Runtime/Fx/` (244 of 244, and `ice/frost-bolt`, new in C#). All 21 categories complete: impacts (11), projectiles (13), fire (12), melee (12), explosions (12), lightning (11), ice (10), water (12), weather (12), nature (13), holy (10), arcane (12), moves (12), shadow (12), status (13), pickups (11), scifi (12), spawn (10), transitions (10), ui (12), critters (12); hgame's bake_list is all among them | golden frames (every frame of every variant); bake json and sheets; `CheckTests`, `CheckRuleTests` |
| category `_lib.js` | `Runtime/Fx/<Category>/<Category>Lib.cs`: impacts, projectiles, fire, melee, explosions, lightning, ice, water, weather, holy, arcane, shadow, status, pickups, scifi, spawn, transitions, ui, critters and nature (`bubble` unused/unported) (`moves` has no `_lib.js`) | through those effects |
