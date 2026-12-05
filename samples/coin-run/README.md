# Coin Run
The camera script also draws the HUD with the `ui` API: a `Coins n/8` counter at the top-left and a centred `You win!` banner once the run is won.

A small 3D game built on the engine: walk a blue box around a walled field and pick up all eight gold coins. One coin sits on a raised platform, so you have to jump for it. Picking up the last coin logs `you win`.

## Controls

| Input | Action |
| --- | --- |
| W A S D or arrow keys | move |
| Space | jump (only on the ground) |

Fall off the field and you respawn at the start.

## What is in it

- `assets/scenes/main.scene`: ground, two platforms, three walls, a sun, the camera, the player and eight coins.
- `assets/scripts/player.luau`: sets horizontal velocity from the `move` axis in `fixed_update`, jumps when a short downward raycast (which skips the player's layer) finds ground, and respawns below y = -10. The player rigidbody has `freezeRotation` set, so contacts never tip the box over.
- `assets/scripts/coin.luau`: spins, counts itself into `state` `coins_total`, and on `on_trigger_entered` from the player adds to `coins`, plays `pickup.wav`, logs the count and destroys itself.
- `assets/scripts/camera.luau`: eases toward a fixed offset behind and above the player and turns to look at it.
- `playtest.json`: a RunScene input script that walks the player through every coin. It logs `you win` on frame 441, about 7.4 seconds in.

## Run it headless

From the repository root:

```bash
dotnet run --project tools/LuauEngine.RunScene -c Release -- \
  --scene samples/coin-run/assets/scenes/main.scene \
  --frames 600 --input samples/coin-run/playtest.json
```

The JSON summary lists the coin logs, `you win`, and the final player position. Coins that were collected are gone from `objects`.

Add `--out artifacts/coin-run/end.png` to render the last frame to a PNG. Use a smaller `--frames` value to capture an earlier moment.

`CoinRunSampleTests` runs the same playtest in the test suite.
