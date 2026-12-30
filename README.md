# Disclaimer
im a russian guy so im trying to keep this on english but my grammar will be bad, excuse me please.

also mod is ai assisted slop and i haеe it myself but it is cool :D



# NoBoneDeal

A 3-team multiplayer gamemode mod for **BONELAB** built on the [BONELAB Fusion](https://github.com/Lakatrazz/BONELAB-Fusion) Gamemode SDK. It is a port of the Roblox gamemode *No Big Deal*.

Players are split into three teams — **Renetti**, **Halfwel**, and **Bergmann** — and teleported to team spawn points that you record in-game and persist to a JSON config file.

## Features

- Custom **No Bone Deal** gamemode registered in Fusion's gamemode menu
- Three teams with unique barcodes: `NoBoneDeal.Team.Renetti`, `NoBoneDeal.Team.Halfwel`, `NoBoneDeal.Team.Bergmann`
- Five-round workweek (Monday-Friday) with Intermission, Negotiation, Day, and Ending phases
- Up to 5 players per company (15 players); extra players spectate, and players can switch companies during Intermission from the **No Bone Deal > Team** menu
- Negotiation: buy gear in the Store and plan while PvP is disabled; Day: PvP enabled with the round mission active
- Friday is always a **Dead Drop** round; the Day timer accelerates when 60% of living players are in their own HQ after 08:00 remaining, and the round ends early if the last living company is back in its own HQ
- Local points wallet: unspent points carry over between days, purchased gear is cleared at the end of each day
- Automatic team avatars: Renetti, Halfwel, and Bergmann use their company avatar; spectators and dead players use the Alamont avatar until they revive (your own avatar is restored when the gamemode stops)
- In-game settings menu to record, reload, and clear team spawn points and the Dead Drop location
- Spawn points saved to `UserData/NoBoneDeal/Spawns.json`, so they survive restarts
- Each team spawns at a random saved point for its team
- Host creates Fusion `GamemodeMarker`s at saved positions and teleports all players to their team's spawn
- Popup notifications for phases, team assignment, timer acceleration, and round results

## Requirements

**To play**

- [MelonLoader](https://melonwiki.xyz/) installed for BONELAB
- [BONELAB Fusion](https://github.com/Lakatrazz/BONELAB-Fusion) installed in `Mods/`
- [BoneLib](https://github.com/yowchap/BoneLib)
- [Content](https://mod.io/g/bonelab/m/no-big-deal-pack)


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
├── README.md
├── .gitignore
└── src/
    ├── AssemblyInfo.cs         # Assembly metadata
    ├── Mod.cs                  # MelonMod entry point, registers the gamemode with Fusion
    ├── Gamemodes/
    │   └── NoBoneDealGamemode.cs   # Gamemode: teams, phases, spawns, teleporting, win rules
    ├── Rounds/
    │   └── Rounds.cs               # Round phases, snapshot, missions/day helpers
    ├── Spawning/
    │   └── PropSpawner.cs          # Synced project / store prop spawning and cleanup
    └── Store/
        ├── StoreCatalog.cs         # Store items and prices
        ├── StoreMenu.cs            # BoneMenu Store + Team pages
        └── PointsWallet.cs         # Local wallet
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
3. Every player is assigned to one of the three companies at random (up to 5 per company; extra players spectate).
4. Each day runs **Intermission (1:00) -> Negotiation (2:30) -> Day (10:00) -> Ending (0:30)**.
5. During **Intermission**, open **No Bone Deal > Team** to switch companies or spectate.
6. During **Negotiation**, buy gear in **No Bone Deal > Store**; PvP is disabled.
7. During **Day**, PvP is enabled. On Friday the project spawns at the Dead Drop location.
8. After Friday's Ending, the workweek ends and the gamemode stops.

### Recording spawn points

Spawn points are configured from the gamemode settings page in the **Teams** group:

| Button | What it does |
| --- | --- |
| **Set Renetti Spawn Here** | Saves your current position as a Renetti spawn point |
| **Set Halfwel Spawn Here** | Saves your current position as a Halfwel spawn point |
| **Set Bergmann Spawn Here** | Saves your current position as a Bergmann spawn point |
| **Set Dead Drop Spawn Here** | Saves your current position as the Friday Dead Drop location |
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

### Gamemode (`src/Gamemodes/NoBoneDealGamemode.cs`)

Lifecycle hooks used:

- **`OnGamemodeRegistered`** – loads `Spawns.json`, registers the `TeamManager`, adds the three companies and Dead Drop tag, and subscribes to team-change, rig-created, and player-metadata events.
- **`OnGamemodeStarted`** – resets every client's local wallet to the starting points; the host resets match scores and, when **Auto-Assign Teams** is enabled, deals players round-robin across the three companies (max 5 each, extras spectate).
- **`OnLevelReady`** – host creates markers for every saved team and Dead Drop position, then starts the first/next round.
- **`OnGamemodeStopped`** – clears round/store props, unassigns teams, resets the wallet, and destroys markers.
- **`OnUpdate`** (host) – drives the authoritative phase timer and, during Day, the HQ acceleration / early-elimination rules.
- **`OnMetadataChanged`** (clients) – parses the host-published `RoundSnapshot` and updates UI, movement lock, rewards, and local notifications.
- **`OnPlayerJoined` / `OnNetworkRigCreated`** (host) – assigns late joiners to the smallest company with space and teleports their rig once it exists.
- **`OnPlayerAssignedToTeam`** – host teleports the player to their company HQ; the local player gets a notification.
- **`CanAttack`** – blocks all PvP outside the Day phase, blocks spectators, and disables friendly fire.

### Round system (`src/Rounds/Rounds.cs`)

- The host keeps the authoritative `RoundSnapshot` and publishes it through `Gamemode.Metadata` under `NoBoneDeal.Round.State`; late joiners receive the current snapshot through Fusion's metadata catch-up.
- Phases: **Intermission (1:00)** team selection -> **Negotiation (2:30)** buy/plan, PvP off -> **Day (10:00)** mission + PvP -> **Ending (0:30)** results and cleanup. After Friday (round 5) the match enters **MatchOver** and stops.
- During Intermission, players use **No Bone Deal > Team** to request a company or spectate. Requests travel through synced player metadata (`NoBoneDeal.Team.Request`); the host validates phase, capacity, and assignment.
- During Day, after 2:00 elapsed (08:00 remaining), if at least 60% of living assigned players are inside their own HQ radius, the rest of the timer runs at 2x speed.
- If only one company still has living players and all of them are back inside their own HQ, the Day ends early for that company.
- Friday spawns the project at a random `NoBoneDeal.DeadDrop` marker (falling back to a team marker if none is configured).
- Rewards are computed locally from the synced winner: the winning company gets project profit, and living players get a survival cut. Unspent points stay in the wallet between days.

### Team assignment & spawning

- **Auto-Assign Teams** (in the **Teams** settings group) controls automatic assignment; only the host's setting matters.
- On start, players are shuffled and dealt round-robin across three companies, capped at 5 per company. Late joiners go to the smallest company with a free slot; otherwise they spectate.
- Only the host picks the random team marker and sends `PlayerSender.SendPlayerTeleport` to remote players; the host teleports itself locally. This avoids host/client rolling different random markers.
- Manual team assignment remains available for host-side code through `AssignPlayerToTeam(PlayerID, string)`.

## Known limitations

- Spawn points are plain world-space coordinates and therefore only make sense for the level where they were recorded. "Spawn room" detection uses a 12 m radius around saved team spawn points, not real geometry.
- Spectating is simplified: unassigned players are excluded from PvP and rewards nothing more.
- Quota, company replacement, interns, and project/stacks value are not implemented yet; points are a local placeholder for profit.
- Bought Gear do not save at the end of the day for now.

## Credits

- **Lakatrazz** - [BONELAB Fusion](https://github.com/Lakatrazz/BONELAB-Fusion) and its gamemode SDK
- **Yowchap** - [BoneLib](https://github.com/yowchap/BoneLib)
- **minecart** - [No Big Deal PACK (Fusion VC Phone Update)](https://mod.io/g/bonelab/m/no-big-deal-pack)
- Original [No Big Deal](https://www.roblox.com/games/18112334178/No-Big-Deal) place from Roblox

## License

MIT. BlahblahBLah i do not know how to do licence stuff
