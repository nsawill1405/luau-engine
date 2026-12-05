# Sky Hop
The camera script also draws the HUD with the `ui` API: a `Gems n/6` counter at the top-left and a centred `Level complete!` banner once the run is won.

A small 2D platformer built on the engine: hop a blue box up a staircase of grassy platforms, collect all six gems and reach the flag at the top right. The world plays in the XY plane through the 2D physics system, drawn with unlit sprites under an orthographic camera. Touching the flag before every gem is collected logs `collect all gems first`.

## Controls

| Input | Action |
| --- | --- |
| A D or arrow keys | move |
| Space | jump (only on the ground, with a short coyote time) |

The pit below the staircase is open sky: fall in and you respawn at the start.

## What is in it

- `assets/scenes/main.scene`: two ground segments with a pit between them, five rising platforms, a wide flag platform, six gem triggers, the goal flag, an orthographic camera and a sun.
- `assets/sprites/`: tiny generated PNGs for the player, ground, platforms, gems and flag. Sprite pixels map at 100 per world unit, so transform scale does the sizing; the 2D colliders use the same scale-aware sizes.
- `assets/scripts/player.luau`: sets horizontal velocity from the `move` axis in `fixed_update` through `physics2d`, jumps when a short downward raycast (which skips the player's layer) finds ground, allows a 0.1 s coyote time, keeps the box upright, and respawns below y = -8.
- `assets/scripts/gem.luau`: bobs and spins in `update`, counts itself into `state` `gems_total`, and on `on_trigger_entered` from the player adds to `gems`, plays `pickup.wav`, logs the count and destroys itself.
- `assets/scripts/flag.luau`: logs `level complete` once when the player arrives with every gem, or `collect all gems first` once per visit otherwise.
- `assets/scripts/camera.luau`: eases toward the player on X and Y with a small horizontal lead and a fixed Z.
- `playtest.json`: a RunScene input script that climbs the staircase, collects every gem and wins. `level complete` lands at about frame 310, five seconds in.

## Run it headless

From the repository root:

```bash
dotnet run --project tools/LuauEngine.RunScene -c Release -- \
  --scene samples/sky-hop/assets/scenes/main.scene \
  --frames 600 --input samples/sky-hop/playtest.json
```

The JSON summary lists the gem logs, `level complete`, and the final player position on the flag platform. Collected gems are gone from `objects`.

Add `--out artifacts/sky-hop/end.png` to render the last frame to a PNG. Use a smaller `--frames` value to capture an earlier moment.

`SkyHopSampleTests` runs the same playtest in the test suite.
