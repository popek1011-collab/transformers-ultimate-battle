# PlayMode tests

These tests load the real Domination arena and check captures, scoring, transforming, melee, bot spawns, and match flow.
They never change game files. Rule changes go to runtime copies of the configs, and every test checks afterwards that
the saved ones are untouched.

## Not run yet

**None of these tests have been run yet.** They were written without Unity. Delete this section after the first full
run in the Editor.

## Run them in Unity

1. Save your open scenes and leave Play mode.
2. Open **Window > General > Test Runner** and pick **PlayMode**.
3. Press **Run All**. To run one group, double-click it.
4. Keep your hands off until it is done. Your own mouse, keyboard and controller are ignored by the game meanwhile.

If this computer has no `DominationArena` scene, it is built first and removed again afterwards. An arena that is already
there is used as it is. If the link tests fail, run **MetalShift > Build Domination Arena** and try again.

## Run them from the command line

Close Unity first, then run this in PowerShell from the project folder. Use your own Unity path if it differs.

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.7.1f1\Editor\Unity.exe" -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults "$env:TEMP\metalshift-tests.xml" -logFile "$env:TEMP\metalshift-tests.log"
```

Do not add `-quit`. It can close Unity before the tests are done.

## The groups

| File | Checks |
| --- | --- |
| `ArenaLinkTests` | Every link in the built arena is set |
| `CacheCaptureTests` | Capture, contest, neutralize, who counts, and the air column |
| `ScoringTests` | Points with 0 to 3 caches, pause, and match end |
| `TransformTests` | Form, collider, momentum, no cooldown, and no invincibility |
| `MeleeTests` | Side Swipe, Overhead Slam, Uppercut, allies, and no canceling |
| `BotSpawnTests` | 5v5 with one of each role and no duplicates |
| `MatchFlowTests` | Select panel, countdown, match end, respawn, rematch, and hero change |
| `DefaultValueTests` | The documented default values |

`Starting_as_a_Syndicate_character_keeps_teams_even` is ignored on purpose until the full character select exists.

## Good to know

- Tuning for the tests is in `Tests/Data/QaTestConfig.asset`.
- If you change a default value on purpose, update it in `DefaultValueTests`. The other tests read the configs.
- The tests find game classes by name (`Support/Game.cs`), because the game scripts have no assembly definition. After
  a rename, the test says which name is missing.
- Each test runs in its own fresh arena at a fixed 0.02 seconds per frame, so results do not depend on computer speed.
