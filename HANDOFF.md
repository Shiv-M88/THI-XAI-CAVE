# Notes

Quick practical notes for picking this project back up.

## Running it

1. Open the project in Unity (6000.4.10f1) and open `Assets/Scenes/Main.unity`.
2. Press Play. A Baseline trial starts: you're the pedestrian, the car comes from
   your left.
3. Walk across when you decide. When you reach the far sidewalk (or after 60s) the
   trust prompt appears - press `1`-`7`. The next trial starts automatically.
4. `2` switches to XAI (with the displays), `1` back to Baseline, `3`/`4` are the
   third-person versions, `R` resets, `Esc` quits.

## Data

CSV files are written to (macOS):
`~/Library/Application Support/THI/XAI CAVE - Explainable AV Test Scenario/logs/`
- `..._events.csv` - every event with timestamps
- `..._summary.csv` - one row per trial with the numbers

Both flush after each line, so they survive a crash.

## Good to know

- The scene is built from code by `SceneBuilder` (menu *XAI CAVE > Rebuild All*).
  Editing `Main.unity` by hand won't stick - change `SceneBuilder` and rebuild.
- The car model (`Assets/Models/Cybertruck.fbx`) transform is set with constants
  at the top of `SceneBuilder`.
- No automated tests - checked by playtesting both conditions.

## Environment

- Unity 6000.4.10f1, URP, macOS.
- Project path has a trailing space in `Unity Projects ` - quote it in the shell.
