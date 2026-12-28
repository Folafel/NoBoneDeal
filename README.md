# NoBoneDeal

A starter **gamemode mod** for [BONELAB Fusion](https://github.com/Lakatrazz/BONELAB-Fusion).

## Project layout

```
/NoBoneDeal/
├── NoBoneDeal.sln                 # Visual Studio solution (references LabFusion)
├── README.md
├── .gitignore
└── NoBoneDeal/
    ├── NoBoneDeal.csproj          # .NET 6 class library (MelonLoader mod)
    ├── module.json                # Mod manifest (optional, used by some mod managers)
    ├── Mod.cs                     # MelonMod entry point; registers gamemodes
    ├── Properties/
    │   └── AssemblyInfo.cs
    └── Gamemodes/
        └── NoBoneDeal.cs          # Example Gamemode subclass
```

## How Fusion gamemodes work

Fusion discovers gamemodes by scanning an assembly for types that inherit from
`LabFusion.SDK.Gamemodes.Gamemode`. The mod's `MelonMod.OnInitializeMelon()`
calls `GamemodeRegistration.LoadGamemodes(Assembly)` to register them.

Key `Gamemode` members you can override:

- `Title`, `Author`, `Description` — shown in the gamemode menu
- `Barcode` — unique identifier (defaults to `Author.Title`)
- `DisableDevTools`, `DisableSpawnGun`, `DisableManualUnragdoll` — cheat flags
- `CheckReadyConditions()` — whether the gamemode can start
- `CreateSettingsGroup()` — settings shown in the Fusion menu
- `OnGamemodeStarted()` / `OnGamemodeStopped()` — lifecycle
- `OnUpdate()` / `OnFixedUpdate()` / `OnLateUpdate()` — per-frame ticks
- `OnPlayerJoined(PlayerID)` / `OnPlayerLeft(PlayerID)` — player events

See `LabFusion\src\SDK\Gamemodes\Gamemode.cs` and the built-in gamemodes under
`LabFusion\src\SDK\Gamemodes\Built In\` for reference.

## Prerequisites

1. Install the [.NET 6 SDK](https://dotnet.microsoft.com/download) (the project targets `net6.0`).
2. Install BONELAB with **MelonLoader** and the **LabFusion** mod.
3. Set the `BONELAB_DIR` environment variable to your BONELAB install folder
   (the folder that contains `MelonLoader/`), e.g.:

   ```powershell
   setx BONELAB_DIR "C:\Program Files (x86)\Steam\steamapps\common\BONELAB"
   ```

   Then restart your terminal / Visual Studio so the variable takes effect.

   The project references the same Il2Cpp/Unity assemblies that LabFusion uses,
   resolved from `$(BONELAB_DIR)\MelonLoader\`.

## Building

Open `NoBoneDeal.sln` in Visual Studio (or run from the command line):

```powershell
# From D:\BonelabModding\NoBoneDeal
dotnet build NoBoneDeal.sln -c Release
```

The built `NoBoneDeal.dll` will be in `NoBoneDeal\bin\Release\net6.0\`.

## Installing the mod

Copy the built `NoBoneDeal.dll` (and its `NoBoneDeal.pdb` if desired) into your
BONELAB MelonLoader mods folder:

```
<BONELAB_DIR>\MelonLoader\Mods\NoBoneDeal.dll
```

LabFusion (`LabFusion.dll`) must also be installed in the same `Mods` folder,
since this gamemode depends on the Fusion SDK.

Launch BONELAB, open the Fusion menu, and you should see **No Bone Deal** in the
gamemode list.

## Guardrails

This project is for learning / creating gamemode content only. Per the Fusion
AGENTS.md, do not use this template to create cheats, aimbots, server griefing
tools, ban evasion, or impersonation features.

## License

MIT — see the BONELAB-Fusion `LICENSE` if you reuse Fusion code.
