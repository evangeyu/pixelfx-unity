# pixelfx for Unity

A C# port of [pixelfx](https://github.com/patch-gg/pixelfx): code-drawn pixel art effects, ported line for line from the
JavaScript original, following the method of [pixelfx-godot](https://github.com/winkidney/pixelfx-godot)'s GDScript port.

It contains the whole core (numbers, randomness, noise, easing, colors, sorting, the painter, fonts, the simulation, the
character rig, acts, moves), a baker that turns effects into sprite sheets and json, C# versions of pixelfx's check and
contact-sheet tools, all 244 effects of pixelfx across its 21 categories, and effects written in C# (`ice/frost-bolt`).
Every effect is kept by frozen golden data (`Tests/Golden`). New effects are written in C# (see
`Documentation~/PORTING.md`); `Documentation~/CATALOG.md` lists them all.

## Install

Reference it from a project's `Packages/manifest.json` as a local package, and list it as testable to run its tests:

```json
"dependencies": {
  "com.pixelfx.unity": "file:/path/to/pixelfx-unity"
},
"testables": ["com.pixelfx.unity"]
```

Then tell the Tools/PixelFx menus where the project keeps its files: set `PixelFx.Editor.PixelFxSettings` (the bake list,
where baked sheets, prefabs and materials go, the generated constants file) from an `[InitializeOnLoad]` class in one of
the project's Editor folders; `Editor/PixelFxSettings.cs` shows how. The light shader needs URP.

The package's `.meta` files are committed, so asset GUIDs (the light shader's, which materials point at) are the same in
every checkout. They are in Tuanjie's format; a new file gets its `.meta` when the editor imports it, commit it with the
file.

## Layout

| Path | What |
|---|---|
| `Runtime/Core/` | the core (`PixelFx.Runtime`, no UnityEngine dependency) |
| `Runtime/Fx/` | the effects, by category, and `Registry.cs` |
| `Runtime/Bake/` | frames to sprite sheets and json (`Baker`); `Check` (check.mjs), `Preview` (contact sheets), `Golden` (freezing golden data), `Png`, `Catalog` |
| `Editor/` | the Tools/PixelFx menus: bake a bake_list.json, build Animator prefabs from the sheets, check, preview, freeze; `PixelFxSettings` (the host project's paths); `FxTools` (`PixelFx.Editor`) |
| `Shaders/` | the light layer's additive shader (`PixelFx/LightAdditive`, URP) |
| `Tests/Editor/` | EditMode tests: golden frames, bakes, check rules, core values |
| `Tests/Golden/` | golden data: `fx/<id>.json` (every frame of every variant hashed) and `fx/<id>.png` (sampled frames), `bake.json` |
| `Tests/Fixtures/core.json` | reference values for the core (hash, noise, colors, painter, rig) |
| `Tools~/dotnet-test/` | the tests outside Unity on Linux, contact sheets and freezing from the command line |
| `Documentation~/` | `PORTING.md` (rules for writing effects), `CATALOG.md` (every effect) |

## Checking

In Unity: Test Runner > EditMode > `PixelFx.Tests.Editor`. On Linux without Unity (C# 9 / CoreCLR; Unity's Mono stays the
authority):

```bash
PFX_TEST_WORKERS=8 bash Tools~/dotnet-test/run.sh                       # every test, 8 NUnit workers (default 4), ~1.5 min
PFX_GOLDEN_STRICT=1 PFX_TEST_WORKERS=8 bash Tools~/dotnet-test/run.sh   # and every frame's hash bit for bit (Linux)
PFX_TEST_WORKERS=1 bash Tools~/dotnet-test/run.sh                       # serial run
PFX_SHEET=ice/frost-bolt PFX_SHEET_ZOOM=4 bash Tools~/dotnet-test/run.sh --filter Name=Sheet   # records/ice/frost-bolt.png
bash Tools~/dotnet-test/run.sh --filter Name=Freeze                   # golden data for effects that have none
```

The Linux runner schedules Golden and checker cases by effect. Set `PFX_TEST_WORKERS` to control concurrency.
Each effect is stepped in frame order. `Freeze` freezes effects in parallel (`PFX_TEST_WORKERS`); the other
artifact-writing tests run serially.

`GoldenTests` compares the sampled frames with a tolerance (0.5% of the pixels drawn) and the per-frame hashes and random
draws exactly only with `PFX_GOLDEN_STRICT=1`; the data is frozen on Linux, so Unity on Mono may move a pixel here and
there. It writes diff images and an effect-ID-sorted `report.tsv` to `Temp/pixelfx-golden/`.
Refreeze an effect only when the change is meant (`PFX_FREEZE=<id>`).

## License

MIT, like pixelfx. See LICENSE and NOTICE.md.
