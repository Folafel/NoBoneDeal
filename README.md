# NoBoneDeal

A starter **3-team gamemode mod** for [BONELAB Fusion](https://github.com/Lakatrazz/BONELAB-Fusion).

Teams: **Renetti**, **Halfwel**, **Bergmann**. Players are assigned to a team and spawn at their team's dedicated spawnpoints.

## Project layout

```
/NoBoneDeal/
├── NoBoneDeal.sln                 # Visual Studio solution
├── NoBoneDeal.csproj              # .NET 6 class library (MelonLoader mod)
├── module.json                    # Mod manifest (optional, used by some mod managers)
├── README.md
├── .gitignore
├── src/
│   ├── Mod.cs                     # MelonMod entry point; registers gamemodes with Fusion
│   └── Gamemodes/
│       └── NoBoneDeal.cs          # 3-team Gamemode subclass (teams + spawnpoints)
```

## How it works

**Mod entry point (`src/Mod.cs`)**
- Inherits `MelonMod`
- Decorated with `[assembly: MelonInfo(...)]` and `[assembly: MelonGame("Stress Level Zero", "BONELAB")]`
- `OnInitializeMelon()` calls `GamemodeRegistration.LoadGamemodes(ModAssembly)`, which auto-discovers any class inheriting from `LabFusion.SDK.Gamemodes.Gamemode` and registers it with Fusion

**Gamemode (`src/Gamemodes/NoBoneDeal.cs`)**
- 3 teams created as `Team` objects and registered with `TeamManager`
- Each team has a unique `BoneTagReference` barcode (`NoBoneDeal.Team.Renetti`, `NoBoneDeal.Team.Halfwel`, `NoBoneDeal.Team.Bergmann`)
- On gamemode start (host only): `TeamManager.AssignToRandomTeams()` distributes players across the 3 teams
- On level ready: `GamemodeHelper.CreateMarkers()` spawns `GamemodeMarker` GameObjects at team positions, tagged with the appropriate team barcode
- On player assigned to a team: `SpawnPlayerAtTeamSpawnpoint()` filters markers by the player's team tag using `GamemodeMarker.FilterMarkers(tag)`, picks a random marker, and teleports the player there
- Remote players are teleported by the host via `networkPlayer.RigRefs.RigManager.TeleportToPosition(...)`
- On gamemode stop: teams are unassigned and spawnpoints are reset

## Spawnpoint system

Spawnpoints are `GamemodeMarker` components in the level. Each marker can be tagged with one or more team barcodes. `GamemodeMarker.FilterMarkers(tag)` returns only markers matching a given team barcode.

Your current implementation creates markers at runtime in `OnLevelReady()`:

```csharp
var RenettiSpawns = new Vector3[] { new Vector3(0, 0, 0) };
var HalfweSpawns = new Vector3[] { new Vector3(0, 0, 0) };
var BergmannSpawns = new Vector3[] { new Vector3(0, 0, 0) };

GamemodeHelper.CreateMarkers(RenettiSpawns, "NoBoneDeal.Team.Renetti");
GamemodeHelper.CreateMarkers(HalfweSpawns, "NoBoneDeal.Team.Halfwel");
GamemodeHelper.CreateMarkers(BergmannSpawns, "NoBoneDeal.Team.Bergmann");
```

**Note:** All three teams currently spawn at `(0, 0, 0)`. Update the `Vector3` positions to distinct coordinates so each team spawns in a different location. Markers are recreated on every level load, which can leave duplicates from previous rounds — consider cleaning up old markers if you restart the gamemode frequently.

## Prerequisites

1. Install the [.NET 6 SDK](https://dotnet.microsoft.com/download) (the project targets `net6.0`).
2. Install BONELAB with **MelonLoader** and the **LabFusion** mod.
3. Set the `BONELAB_DIR` environment variable to your BONELAB install folder (the folder that contains `MelonLoader/`), e.g.:

   ```powershell
   setx BONELAB_DIR "G:\SteamLibrary\steamapps\common\BONELAB"
   ```

   Restart your terminal / Visual Studio so the variable takes effect.

   The project references the same Il2Cpp/Unity assemblies that LabFusion uses, resolved from `$(BONELAB_DIR)\MelonLoader\`.

## Building

### Step 1: Build LabFusion (required dependency)
LabFusion must be built first so `LabFusion.dll` is available in the game's Mods folder:

```powershell
dotnet build ..\BONELAB-Fusion\LabFusion\LabFusion.csproj -c Release -p:BONELAB_DIR="G:\SteamLibrary\steamapps\common\BONELAB"
```

### Step 2: Build NoBoneDeal

```powershell
# From D:\BonelabModding\NoBoneDeal
dotnet build NoBoneDeal.csproj -c Release
```

The built `NoBoneDeal.dll` will be in `bin\Release\net6.0\`.

The `.csproj` includes a `CopyToModsFolder` target that automatically copies the compiled DLL (and PDB, if present) to `$(BONELAB_DIR)\Mods` after a successful build.

## Installing the mod

The build step auto-copies `NoBoneDeal.dll` to `<BONELAB_DIR>\MelonLoader\Mods\`. If you prefer to copy manually:

```
<BONELAB_DIR>\MelonLoader\Mods\NoBoneDeal.dll
```

LabFusion (`LabFusion.dll`) must also be installed in the same `Mods` folder, since this gamemode depends on the Fusion SDK.

Launch BONELAB, open the Fusion menu, and you should see **No Bone Deal** in the gamemode list.

## Team assignment

- Host assigns players randomly to Renetti, Halfwel, or Bergmann on gamemode start
- Players keep their team for the duration of the gamemode
- `AssignPlayerToTeam(playerID, "Renetti")` (host only) allows manual assignment from code
- Late-joining players are handled by `OnPlayerAssignedToTeam` which spawns them at their team's spawnpoint

## Guardrails

This project is for learning / creating gamemode content only. Per the Fusion `AGENTS.md`, do not use this template to create cheats, aimbots, server griefing tools, ban evasion, or impersonation features.

## License

MIT — see the BONELAB-Fusion `LICENSE` if you reuse Fusion code.
