# pixelfx for Unity

A C# port of [pixelfx](https://github.com/patch-gg/pixelfx): code-drawn pixel art effects, ported line for line from the
JavaScript original and checked against it value for value and frame for frame. It follows the method of
[pixelfx-godot](https://github.com/winkidney/pixelfx-godot)'s GDScript port and reuses its reference tooling.

Status: **M4.** The whole core (numbers, randomness, noise, easing, colors, V8's sort, the painter, fonts, the simulation,
the character rig, acts, moves), the baker (hgame's only baker; it matched hgame's former `tools/pixelfx/bake.mjs` byte for
byte), C# twins of pixelfx's check and contact-sheet tools, all 244 effects of pixelfx across its 21 categories, each
matched frame for frame against the JS, and effects written in C# since (`ice/frost-bolt`). The JS is no longer needed:
every effect is kept by frozen golden data (`Tests/Golden`), frozen from the JS for the ported effects. New effects are
written in C# (see `Documentation~/PORTING.md`); `Documentation~/CATALOG.md` lists them all.

## Install

Reference it from a project's `Packages/manifest.json` as a local package, and list it as testable to run its tests:

```json
"dependencies": {
  "com.pixelfx.unity": "file:/path/to/pixelfx-unity"
},
"testables": ["com.pixelfx.unity"]
```

## Layout

| Path | What |
|---|---|
| `Runtime/Core/` | the core (`PixelFx.Runtime`, no UnityEngine dependency) |
| `Runtime/Fx/` | the effects, by category, and `Registry.cs` |
| `Runtime/Bake/` | frames to sprite sheets and json (`Baker`); `Check` (check.mjs), `Preview` (contact sheets), `Golden` (freezing golden data), `Png`, `Catalog` |
| `Editor/` | writing a bake to PNG and json, running a whole bake_list.json, `FxTools` for check, preview and freezing (`PixelFx.Editor`) |
| `Tests/Editor/` | EditMode tests: golden frames, bakes, check rules, core values |
| `Tests/Golden/` | golden data: `fx/<id>.json` (every frame of every variant hashed) and `fx/<id>.png` (sampled frames), `bake.json` |
| `Tests/Fixtures/core.json` | core values recorded from the JS (V8 math, painter, rig) |
| `Tools~/dotnet-test/` | the tests outside Unity on Linux, contact sheets and freezing from the command line |
| `Documentation~/` | `PORTING.md` (rules for writing effects), `CATALOG.md` (every effect) |

## Checking

In Unity: Test Runner > EditMode > `PixelFx.Tests.Editor`. On Linux without Unity (C# 9 / CoreCLR; Unity's Mono stays the
authority):

```bash
bash Tools~/dotnet-test/run.sh                                        # every test
PFX_SHEET=ice/frost-bolt PFX_SHEET_ZOOM=4 bash Tools~/dotnet-test/run.sh --filter Name=Sheet   # records/ice/frost-bolt.png
bash Tools~/dotnet-test/run.sh --filter Name=Freeze                   # golden data for effects that have none
```

`GoldenTests` fails when an effect draws a single pixel differently from its golden data and writes a diff image to
`Temp/pixelfx-golden/`. Refreeze an effect only when the change is meant (`PFX_FREEZE=<id>`).

## License

MIT, like pixelfx. See LICENSE and NOTICE.md.
