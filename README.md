# pixelfx for Unity

A C# port of [pixelfx](https://github.com/patch-gg/pixelfx): code-drawn pixel art effects, ported line for line from the
JavaScript original and checked against it value for value and frame for frame. It follows the method of
[pixelfx-godot](https://github.com/winkidney/pixelfx-godot)'s GDScript port and reuses its reference tooling.

Status: **M3.** The whole core (numbers, randomness, noise, easing, colors, V8's sort, the painter, fonts, the simulation,
the character rig, acts, moves), a C# baker equal to hgame's `tools/pixelfx/bake.mjs` (now hgame's default baker), C# twins
of pixelfx's check and contact-sheet tools, and all 244 effects across all 21 categories (impacts, projectiles, fire, melee, explosions, lightning, ice, water, weather, nature, holy, arcane, moves, shadow, status, pickups, scifi, spawn, transitions, ui and critters, the 7 hgame bakes among them), each checked frame for frame against the JS.
Effects not ported yet are still baked from the JS original. New effects are written in C# (see `Documentation~/PORTING.md`).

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
| `Runtime/Fx/` | ported effects, by category, and `Registry.cs` |
| `Runtime/Bake/` | frames to sprite sheets and json, as hgame's bake.mjs; `Check` (check.mjs) and `Preview` (contact sheets) |
| `Editor/` | writing a bake to PNG and json, running a whole bake_list.json, `FxTools` for check and preview (`PixelFx.Editor`) |
| `Tests/Editor/` | EditMode tests against values recorded from the JS (`Tests/Fixtures/`) |
| `Tools~/ref.mjs` | writes the reference data from a pixelfx checkout (`PIXELFX_ROOT`, Node 24) |
| `Documentation~/PORTING.md` | how to port: names, numbers, colors, collections |

## Checking

```bash
PIXELFX_ROOT=/path/to/pixelfx node Tools~/ref.mjs --fixtures   # regenerate Tests/Fixtures/core.json (Node 24)
PIXELFX_ROOT=/path/to/pixelfx node Tools~/ref.mjs impacts/hit-spark   # .parity/js/<id>.json, then copy to Tests/Fixtures/fx/
```

Then run the EditMode tests in Unity's Test Runner (or `bash Tools~/dotnet-test/run.sh` on Linux for a C# 9 / CoreCLR check outside Unity).

## License

MIT, like pixelfx. See LICENSE and NOTICE.md.
