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
- `assets/scripts/player.luau`: sets horizontal velocity from the `move` axis in `fixed_update`, jumps when a short downward raycast (which skips the player's layer) finds ground, and respawns below y = -10. The player rigidbody has `freezeRotation` set, so contacts never tip the box over. Input goes through `net.axis(self.entity, "move")` and `net.action_pressed(self.entity, "jump")`, so the same script drives a locally owned player offline and a remote peer's player on a host.
- `assets/scenes/main.scene` also has a `Player 2` object with a `network_player` component. That object is a per-player template: it never spawns offline, but a host spawns one owned copy for each joining peer, tinted red, and destroys it when the peer leaves.
- `assets/scripts/camera.luau` runs with `run_on` `"everyone"`: on a client it follows `net.local_entity()`, everywhere else it follows `Player`. The HUD it draws reads the replicated shared state, so the coin counter works on clients too.
- `assets/scripts/coin.luau`: spins, counts itself into `state` `coins_total`, and on `on_trigger_entered` from the player adds to `coins`, plays `pickup.wav`, logs the count and destroys itself.
- `assets/scripts/camera.luau`: eases toward a fixed offset behind and above the player and turns to look at it.
- `playtest.json`: a RunScene input script that walks the player through every coin. It logs `you win` on frame 441, about 7.4 seconds in.

## Play it co-op

Press **Host** in the editor's Network menu and share the join code from the console or the status bar chip. A second editor presses **Join…**, enters the host's address, port 7780 and the code, and both players walk the same field — each collects coins into the shared counter. Hosting offline still works exactly as before: Play alone never spawns Player 2.

The session survives its host: when the hosting editor stops with players connected, one of the joined editors becomes the new host in place and the rest reconnect to it, keeping their players, the collected coins and the counter. This works because coins only count themselves once — `coin.luau` counts behind a `counted_` flag in shared state, so the authority scripts restarting on the new host never double-count.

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

## Owner authority

Player 2 uses `authority = owner` replication: the joining client simulates its own player locally with no round trip, and the host validates the movement (20 m/s cap plus slack), clamps anything faster and corrects the owner. Coins stay host-authoritative — pickups are detected on the host from the kinematic player body and replicate back through shared state.
