# Co-op Pause

A mod for The Spell Brigade: any player can pause a co-op run for everyone, and resuming counts down 3-2-1 before
play goes on. What players see and the settings are in [thunderstore/README.md](thunderstore/README.md).

## How it works

The game uses Unity Netcode for GameObjects, with one player hosting. The mod adds its own named message
(`SpellBrigadeCoopPause.State`), the same way the Minimap mod shares found objectives:

1. A player presses P, or opens the Escape menu (`Game/PauseMenuWatch`, reads `PauseMenuManager.IsOpen`). A client sends a pause request to the host; the host handles its own press directly.
2. The host decides (`Core/PauseSession`): pause, count a vote to go on (the countdown starts once enough players with
   the mod have voted, see `VoteRules`), or ignore. Every change gets a higher epoch
   number, and the host sends the new state to everyone. While paused it repeats the state every second, so late
   joiners catch up and a lost message can't leave anyone frozen.
3. Every player with the mod freezes their own game with `Time.timeScale = 0` while paused or counting down, and runs
   the countdown on their own clock (`Core/PauseView`). The host's time scale is what stops enemies and spawns for the
   whole party; each player's own time scale stops their own wizard.
4. Failsafes: a client unfreezes by itself if the host goes quiet for 6 seconds, and everyone unfreezes when the run
   ends or they leave the session. If the game changes the time scale itself while we hold it, that value is what
   gets put back afterwards (`Core/TimeScaleKeeper`).

The mod only acts in co-op (`PauseNet.InCoop`: we joined someone, or we host and another wizard is in the run). In
single player it stays out of the way.

Netcode keeps sending messages while the time scale is 0, since it runs on unscaled time.

## Building

Copy `GamePaths.props.user.example` to `GamePaths.props.user` and point it at your BepInEx folder. Then, with the game
closed:

```bash
dotnet build src/SpellBrigadeCoopPause -c Release -p:DeployToGame=true
```

Tests: `dotnet test tests/SpellBrigadeCoopPause.Tests`. Without the game (e.g. in the cloud), `bash tools/compile-check/check.sh`
compiles the mod against hand-written stand-ins for the game's DLLs: it catches C# mistakes, not API mismatches. Thunderstore zip: `dotnet build src/SpellBrigadeCoopPause -c Release -t:Package`.

## My other mods

- [Dash](https://github.com/stefanws0/Spell-brigade-dash)
- [Minimap](https://github.com/stefanws0/Spell-Bridge-Minimap)
- [Mouse Ping](https://github.com/stefanws0/Spell-brigade-mouse-ping)
