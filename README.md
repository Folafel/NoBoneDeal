# NoBoneDeal

A 3-team multiplayer gamemode mod for **BONELAB** built on the [BONELAB Fusion](https://github.com/Lakatrazz/BONELAB-Fusion) Gamemode SDK. It is a port of the Roblox gamemode *No Big Deal*.

Players are split into three teams — **Renetti**, **Halfwel**, and **Bergmann** — and teleported to team spawn points that you record in-game and persist to a JSON config file.

## Features

- Custom **No Bone Deal** gamemode registered in Fusion's gamemode menu
- Three teams with unique barcodes: `NoBoneDeal.Team.Renetti`, `NoBoneDeal.Team.Halfwel`, `NoBoneDeal.Team.Bergmann`
- Random team assignment when the gamemode starts
- In-game settings menu to record, reload, and clear team spawn points
- Spawn points saved to `UserData/NoBoneDeal/Spawns.json`, so they survive restarts
- Each team spawns at a random saved point for its team
- Host creates Fusion `GamemodeMarker`s at saved positions and teleports all players to their team's spawn
- Popup notifications when the gamemode starts/stops and when the spawn config changes

## Requirements

**To play**

- BONELAB (Steam / PC)
- [MelonLoader](https://melonwiki.xyz/) installed for BONELAB
- [BONELAB Fusion](https://github.com/Lakatrazz/BONELAB-Fusion) installed in `Mods/`

**To build**

- .NET SDK able to target `net6.0` (the .NET 6 SDK or newer)
- BONELAB installed with MelonLoader and its generated Il2Cpp assemblies
- `LabFusion.dll` present in `<BONELAB_DIR>\Mods\`
- `BoneLib.dll` present in `<BONELAB_DIR>\Mods\` (referenced by the `.csproj`, currently unused by the code)

## Project structure

```
NoBoneDeal/
├── NoBoneDeal.sln              # Visual Studio solution
├── NoBoneDeal.csproj           # .NET 6 class library (MelonLoader mod)
├── module.json                 # Mod manifest
├── README.md
├── .gitignore
└── src/
    ├── AssemblyInfo.cs         # Assembly metadata
    ├── Mod.cs                  # MelonMod entry point, registers the gamemode with Fusion
    └── Gamemodes/
        └── NoBoneDeal.cs       # The gamemode: teams, settings, spawn points, teleporting
```

## Building

The project resolves its Unity, Il2Cpp, and mod assemblies from a `BONELAB_DIR` environment variable. Point it at your BONELAB installation folder (the one that contains `MelonLoader/`):

```powershell
setx BONELAB_DIR "C:\Program Files (x86)\Steam\steamapps\common\BONELAB"
```

Restart your terminal / IDE afterwards so the variable is picked up.

Then build:

```powershell
# From the NoBoneDeal folder
dotnet build NoBoneDeal.csproj -c Release
```

The compiled mod is written to `bin\Release\net6.0\NoBoneDeal.dll`.

The `CopyToModsFolder` MSBuild target in the `.csproj` automatically copies `NoBoneDeal.dll` (and its `.pdb`, if present) into `$(BONELAB_DIR)\Mods` after a successful build.

> If the build fails with a large number of missing reference errors, `BONELAB_DIR` is probably pointing to the wrong folder or the variable hasn't been picked up by your shell yet.

## Installation

If you built the project yourself, the DLL is already copied to `<BONELAB_DIR>\Mods\`. To install manually:

1. Copy `NoBoneDeal.dll` into `<BONELAB>\Mods\`.
2. Make sure `LabFusion.dll` is in the same `Mods` folder.
3. Launch BONELAB.

## Usage

1. Open the Fusion menu and select the **No Bone Deal** gamemode.
2. Start the server / gamemode as host.
3. Every player is assigned to one of the three teams at random.
4. Players spawn at a random saved spawn point for their team.

### Recording spawn points

Spawn points are configured from the gamemode settings page in the **Teams** group:

| Button | What it does |
| --- | --- |
| **Set Renetti Spawn Here** | Saves your current position as a Renetti spawn point |
| **Set Halfwel Spawn Here** | Saves your current position as a Halfwel spawn point |
| **Set Bergmann Spawn Here** | Saves your current position as a Bergmann spawn point |
| **Reload Spawn Config** | Re-reads `Spawns.json` from disk |
| **Clear All Spawns** | Removes all saved spawn points and writes an empty config |

Each spawn is the local player's feet position (`physicsRig.feet`) at the moment you press the button. Pressing a button multiple times adds multiple spawn points for that team, and players spawn at a random one of them.

> Spawn points are stored as world-space coordinates, so they are specific to the level in which they were recorded. Re-record them after changing levels.

### Config file

Spawn points are stored in JSON at:

```
<BONELAB>\UserData\NoBoneDeal\Spawns.json
```

Format: a dictionary mapping team barcode to a list of `[x, y, z]` positions.

```json
{
  "NoBoneDeal.Team.Renetti": [
    [1.5, 0.0, 2.0],
    [3.0, 0.0, -1.25]
  ],
  "NoBoneDeal.Team.Halfwel": [
    [-2.0, 0.0, 4.0]
  ],
  "NoBoneDeal.Team.Bergmann": [
    [0.0, 0.0, 8.0]
  ]
}
```

You can edit this file by hand; use **Reload Spawn Config** or restart the game to pick up changes.

## How it works

### Mod entry point (`src/Mod.cs`)

- The assembly is registered as a MelonLoader mod for BONELAB with `[assembly: MelonInfo(...)]` and `[assembly: MelonGame("Stress Level Zero", "BONELAB")]`.
- `OnEarlyInitializeMelon()` stores the mod instance and assembly.
- `OnInitializeMelon()` calls `GamemodeRegistration.LoadGamemodes(ModAssembly)`, which auto-discovers every class inheriting from `LabFusion.SDK.Gamemodes.Gamemode` and registers it with Fusion.

### Gamemode (`src/Gamemodes/NoBoneDeal.cs`)

Lifecycle hooks used:

- **`OnGamemodeRegistered`** – loads `Spawns.json`, registers the `TeamManager` with this gamemode, adds the three teams, and subscribes to team-change and `NetworkPlayer.OnNetworkRigCreated` events.
- **`OnGamemodeStarted`** (host only) – when **Auto-Assign Teams** is enabled, unassigns all players and assigns them evenly at random across the three teams; shows a *"Start DEALING!"* popup.
- **`OnGamemodeStopped`** (host) – unassigns all players and shows *"No more deals"*; then resets spawn point overrides and destroys the team markers created for the round.
- **`OnLevelReady`** (host only) – for each team with saved positions, calls `GamemodeHelper.CreateMarkers(...)` to spawn `GamemodeMarker` objects tagged with the team barcode, then teleports every player to a random marker belonging to their team.
- **`OnPlayerJoined`** (host only) – when a player joins mid-game and **Auto-Assign Teams** is enabled, assigns them to the team with the fewest players via `TeamManager.AssignToSmallestTeam`.
- **`OnNetworkRigCreated`** (host only) – once a remote player's rig exists, teleports them to their team's spawn point (late joiners' rigs don't exist yet at join time).
- **`OnPlayerAssignedToTeam`** – teleports the local player when assigned; the host also teleports remote players when their team is assigned.
- **`CheckReadyConditions`** – the gamemode can start once at least one player is present.

### Team assignment

- **Auto-Assign Teams** (in the **Teams** settings group) controls whether teams are assigned automatically. Only the host's setting matters, since team changes are host-authoritative.
- On start, players are shuffled and dealt round-robin across the three teams, so team sizes stay as even as possible.
- Late joiners are assigned to the least-populated team; when the toggle is off they stay unassigned until the host assigns them.

### Spawning

`SpawnPlayerAtTeamSpawnpoint(PlayerID)` mirrors Fusion's built-in team gamemodes:

- Looks up the player's team via `TeamManager.GetPlayerTeam(player)`.
- Maps the team to its `BoneTagReference` barcode and gets matching markers with `GamemodeMarker.FilterMarkers(tag)`.
- Picks a random marker.
- Teleports the local player with `LocalPlayer.TeleportToPosition(position, Vector3.forward)`.
- On the host, teleports remote players by sending `PlayerSender.SendPlayerTeleport(player.SmallID, position)`, which makes the target client teleport its own rig.

### Manual team assignment

`AssignPlayerToTeam(PlayerID player, string teamName)` is available for host-side code. `teamName` accepts `"Renetti"`, `"Halfwel"`, or `"Bergmann"`. It is not exposed through any UI yet.

## Known limitations / ideas

- Spawn points are plain world-space coordinates and therefore only make sense for the level where they were recorded.
- Markers are created by the host only; non-host clients rely on the host to teleport them (their own `OnPlayerAssignedToTeam` call finds no local markers).
- Manual team assignment is code-only; there is no in-game team picker.
- No scoring/win condition is implemented yet.

## Credits

- **R5dir** – author
- **Lakatrazz** – [BONELAB Fusion](https://github.com/Lakatrazz/BONELAB-Fusion) and its gamemode SDK
- Original *No Big Deal* gamemode concept from Roblox

## License

MIT. If you reuse code from BONELAB Fusion, follow the Lakatrazz/BONELAB-Fusion license as well.
