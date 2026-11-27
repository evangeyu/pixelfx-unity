# Porting pixelfx from JS to C#, and writing effects in C#

Every effect is kept by frozen golden data, and new effects are written in C# (see "Writing a new effect in C#"). The
numbers are .NET's own (`Math.*`, `double` everywhere, a stable merge sort). The rules below hold for both ported and new
effects.

The port is **line for line**: same names, same order, same expressions as the JS in a pixelfx checkout
(`src/core/*.js`, `src/fx/<cat>/<name>.js`). That keeps upstream diffs easy to apply.
The GDScript port in pixelfx-godot already solved most of the JS-to-typed-language problems; read its
`godot/docs/PORTING.md` too, and when in doubt port the *structure* from the `.gd` file and the *truth* from the `.js`.

Status of the core: see the table at the end.

## Checking

- `GoldenTests`: every effect against `Tests/Golden/fx/<id>.json` and `.png` (`Runtime/Bake/Golden.cs` writes them).
  - **Pixels, with a tolerance** (the default): the 16 sampled frames of the default variant are compared with the PNG. A
    frame fails when more than 0.5% of the pixels drawn differ (color), or differ by more than 8 in a channel (light), and
    more than 2 pixels (`MAX_FRACTION`, `ALWAYS_OK`, `Golden.VISIBLE`). Any difference writes a diff image to
    `Temp/pixelfx-golden/<id>.diff.png` (golden, now, the difference; color, then light), and every effect gets a line in
    `Temp/pixelfx-golden/report.tsv` (worst frame, frames whose hash changed, frames whose random draws changed).
  - **Hashes, exactly** (`PFX_GOLDEN_STRICT=1`): every frame of every variant (default, flip, angle, pal4, recolor, seed7,
    light, stop for loops) must hash the same, color and light, and draw the same random numbers (count and xor of every
    `Rng.next()`). Without it they are only reported. The first frame that differs is reported with what differs: a wrong
    random count points at the simulation, a wrong color with the right count at the drawing.
  - The act timing (windup, recovery, hits, poses) and meta are always exact.
- The golden data is frozen on Linux (CoreCLR), where the dotnet harness passes `PFX_GOLDEN_STRICT=1`; Unity (Mono,
  Windows/macOS) may differ in the last bit of `Math.*`, a pixel here and there, which the tolerance absorbs.
  `EveryEffectIsFrozen` fails while a registered effect has none.
- `Tests/Fixtures/core.json`: reference values for the core (hash, rand, noise, colors, painter and rig hashes). Values
  that go through `Math.*` (hypot, easing, loopNoise) are compared to the last bits.
- In Unity: Window > General > Test Runner > EditMode > `PixelFx.Tests.Editor`. The package must be listed under
  `"testables"` in the host project's `Packages/manifest.json`.
- A deliberate change of what an effect draws: look at the diff images, and if they are right, refreeze that effect
  (`PFX_FREEZE=<id>` with `Name=Freeze`) in the same commit. Never refreeze to make a red test green unseen.
- Outside Unity on Linux, `bash Tools~/dotnet-test/run.sh` (supports `--filter "Name~..."`) compiles `Runtime` and
  `Tests/Editor` under C# 9 / CoreCLR and runs the tests in parallel (`PFX_TEST_WORKERS`, default 4; a full run takes about
  1.5 minutes with 8). Unity's Test Runner on Mono remains the authority. Its header lists the explicit runs: contact sheets
  (`Name=Sheet`), freezing (`Name=Freeze`, parallel too; `Name=FreezeBakes`), the catalog (`Name=WriteCatalog`).
- Tests run effects in parallel, so an effect keeps no shared mutable scratch state: a per-instance field, a
  `[ThreadStatic]` buffer, or a `ConcurrentDictionary` cache whose values depend only on their key.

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
| `Math.hypot(a, b[, c])` | `hypot(a, b[, c])` (`Math.Sqrt` of the sum of squares) |
| `Math.sign`, `Math.sin/cos/tan/pow/exp/acos/asin/atan/cbrt/log`, `Math.log2` | `sign`, `sin`, `cos`, `tan`, `pow`, `exp`, `acos`, `asin`, `atan`, `cbrt`, `log`, `log2` (`Math.*` under the JS names) |
| `Math.floor/ceil/abs/min/max/sqrt/atan2` | `Math.Floor`, `Math.Ceiling`, ... on `double` |
| `TAU`, `Math.PI` | `TAU`, `PI` (or `Math.PI`) |
| `x \| 0` / `x >>> 0` / `Math.imul` | `i32(x)` / `u32(x)` / `imul(a, b)` |
| `hash(...)`, `rand(...)`, `rng(...)`, `new Rng(s)` | the same (1 to 6 numbers without allocation; more go through `params`) |
| `list.sort(cmp)` | `sort(list, cmp)`: stable, like JS. **Never `List.Sort`/`Array.Sort` with a comparator** (not stable) |
| `list.sort(() => R.next() - 0.5)` (a shuffle) | `shuffle(list, R)` (Fisher–Yates, n − 1 draws) |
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
8. **No `float`, no Vector2/Vector3 for math.** They are 32-bit. A JS `Float32Array` is a `double[]` too.
9. **The math functions are .NET's.** `sin`, `cos`, `pow`, ... are `Math.*` under their JS names (keep writing them
   lowercase so effects read like the JS). They can differ between CoreCLR and Mono in the last bit: the
   golden comparison tolerates the odd pixel that moves. Any other `Math` function (`Math.Tanh`, ...) is fine too.
   `a ** b` is `pow(a, b)`.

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
| `Float64Array` / `Float32Array` | `double[]` (both) |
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
the same process. Start each act you compare with `Rig.clearCache()`.

## Porting an effect

1. `Runtime/Fx/<Category>/<Name>.cs`, namespace `PixelFx.Effects`, a class deriving from `Effect` with
   `public const string ID = "<cat>/<name>"` (the JS file's path under `src/fx`), its `port-of:` line, `meta` copied
   from the JS (option numbers as `double`: `["seed"] = 4.0`). If the name is taken by a class in the category's
   lib (water's `Ripples`), the effect class gets an `Fx` suffix (`RipplesFx`, still `Ripples.cs`); the ID is unchanged. Helper types whose names collide across categories (e.g. `Drops`/`Drop` in water vs nature) are nested inside `<Cat>Lib` (`NatureLib.Drops`).
2. A line in `Runtime/Fx/Registry.cs`.
3. A port (or an upstream change applied to one) is checked by eye against the JS running in pixelfx's own gallery,
   through contact sheets, then frozen (`PFX_FREEZE=<id>`), like a new effect.
4. The effect bakes with `Baker.bake` / `PixelFx.Editor.BakeList.run` like any other.

Category helpers (`src/fx/<cat>/_lib.js`) go to `Runtime/Fx/<Cat>/<Cat>Lib.cs`, a static class used with
`using static PixelFx.Effects.<Cat>Lib;`. Port a helper with the first effect that uses it and list it in the file's
header ("Ported so far: ..."), so nothing untested goes in. JS objects that helpers pass around become small classes
(`Swing`, `Spike`, `ImpactsLib.Crack`); particles for `FireLib.looped` derive from `Looped`; extra fields an effect
hangs on a `Bit` go in `flag`, `aux` and `data` (and the explosions' molten `heat`, which their `rock()` reads).

## Baking

`Runtime/Bake/Baker.cs` bakes a bake_list entry: frames (`renderFrames`, `edgeFade`), trimming, dedupe, shelf packing,
json (written by `Json.stringify` as JS writes it, numbers included). `BakeTests` bakes hgame's bake_list entries and one more and compares them with `Tests/Golden/bake.json`: the
json header always, and with `PFX_GOLDEN_STRICT=1` the whole json text and the SHA-1 of each sheet's RGBA bytes (the
pixels are GoldenTests' business); `FreezeBakes` writes them. `Editor/BakeWriter.cs` writes the PNGs and json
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
  `sourceOf(type)` (finds an effect's `.cs` for the unseeded check).
- `Editor/Menus.cs`: the Tools/PixelFx menus (bake, build prefabs, check, preview the bake list, freeze new golden data).
  `Editor/PrefabBuilder.cs`: baked sheets to Animator prefabs and a constants file; `Editor/SheetImporter.cs`: the sheets'
  import settings; `Editor/BakeJson.cs`: the bake json for JsonUtility. Paths, shaders and the constants file's name come
  from `Editor/PixelFxSettings.cs`, which the host project sets from an `[InitializeOnLoad]` class (hgame:
  `Assets/Editor/PixelFx/PixelFxProjectSettings.cs`). `Shaders/PixelFxLightAdditive.shader` (`PixelFx/LightAdditive`,
  URP) is the light layer's additive shader.

- `Runtime/Bake/Golden.cs`: `Golden.freeze(id, make)` (the json and PNG), `Golden.render` (one variant, frame by frame).
  `FxTools.freezeGolden(ids, overwrite)` and `FxTools.unfrozen()` for the Editor (menu Tools/PixelFx/Freeze New Golden Data).
- `Runtime/Bake/Catalog.cs`: `Documentation~/CATALOG.md`, the list of every effect (pixelfx's `tools/list.mjs`): grep it.

There is no C# `act.mjs`: look at an act through `writeContactSheet(..., all: true)`.

## Writing a new effect in C#

Same contract as pixelfx's `docs/AUTHORING.md`, same file shape as a port, minus the JS. `ice/frost-bolt` was the first.

1. `Runtime/Fx/<Category>/<Name>.cs`, `ID = "<cat>/<name>"`, no `port-of:` line (write `// new in C#, not in pixelfx`).
   Use `Rng`/`hash`/`cycle`/`burst` from the seed, never another random source (a shuffle is `shuffle(list, R)`); write
   the math with the lowercase JS names (`sin`, `cos`, `pow`, ...: `Math.*` underneath), like the ported effects. Directional effects face right; ground effects stand on y = 0.
2. A line in `Registry.cs`.
3. Render, look, change: contact sheets via `FxTools.writeContactSheet` (menu Tools/PixelFx/Preview Bake List), or
   `PFX_SHEET=<id> bash Tools~/dotnet-test/run.sh --filter Name=Sheet` on Linux. Change the worst thing each round; at
   least three rounds.
4. `CheckTests` (or the menu Tools/PixelFx/Check Every Effect) until it passes without notes where possible.
5. Freeze its golden data once it looks right: the menu Tools/PixelFx/Freeze New Golden Data, or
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
| `math.js` | `Runtime/Core/Px.Math.cs`, `Px.Ease.cs`, `Rng.cs` | hash, rand, Rng, noise*, round exact; hypot, ease, loopNoise to the last bits; cbrt |
| `color.js` | `Runtime/Core/Px.Color.cs` | fit, at, blend, mix, scale, luma, hex |
| `Array.prototype.sort` | `Runtime/Core/Px.Sort.cs` (stable merge sort, `shuffle`) | sort by key, stability, NaN, shuffle |
| `painter.js` | `Runtime/Core/Painter.cs`, `Ink.cs` | 140 painter hashes (28 shapes x 5 placements) |
| `font.js` | `Runtime/Core/Font.cs` | text in the painter cases, textWidth |
| `shapes.js`, `particles.js` | `Runtime/Core/Px.Shapes.cs`, `Px.Particles.cs` | through the effects |
| `sim.js` | `Runtime/Core/Sim.cs` | sparkle, flare, band, crystal in the painter cases; the classes through the effects |
| `fx.js` | `Runtime/Core/Frame.cs`, `Fx.cs` | composite rounding; createFx through the effects |
| `scene.js` | `Runtime/Core/Px.Scene.cs` | through the effects |
| `actor.js`, `poses.js` | `Runtime/Core/Actor.cs`, `Pose.cs` | through the act tests |
| `rig.js` | `Runtime/Core/Rig.cs` | 14 rig poses (count, box, SHA-1 of xs, ys, color, src, ink) |
| `act.js` | `Runtime/Core/Act.cs` | lerpPose value kinds, an act played on and off the body; the act effects' golden frames |
| `chain.js` | `Runtime/Core/Chain.cs` | through effects that use it |
| tools/lib/fxlib.mjs `renderFrames` | `Runtime/Bake/Render.cs` | through the bake tests |
| hgame `tools/pixelfx/bake_list.json` entries | `Runtime/Bake/Baker.cs`, `Json.cs`, `Editor/BakeWriter.cs` | json and sheet hashes of every bake_list entry and one more |
| effects | `Runtime/Fx/` (244 of 244, and `ice/frost-bolt`, new in C#). All 21 categories complete: impacts (11), projectiles (13), fire (12), melee (12), explosions (12), lightning (11), ice (10), water (12), weather (12), nature (13), holy (10), arcane (12), moves (12), shadow (12), status (13), pickups (11), scifi (12), spawn (10), transitions (10), ui (12), critters (12); hgame's bake_list is all among them | golden frames (every frame of every variant); bake json and sheets; `CheckTests`, `CheckRuleTests` |
| category `_lib.js` | `Runtime/Fx/<Category>/<Category>Lib.cs`: impacts, projectiles, fire, melee, explosions, lightning, ice, water, weather, holy, arcane, shadow, status, pickups, scifi, spawn, transitions, ui, critters and nature (`bubble` unused/unported) (`moves` has no `_lib.js`) | through those effects |
