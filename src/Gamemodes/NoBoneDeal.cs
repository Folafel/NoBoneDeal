using LabFusion.Data;
using LabFusion.Entities;
using LabFusion.Extensions;
using LabFusion.Menu.Data;
using LabFusion.Marrow.Integration; // GamemodeMarker, BoneTagReference
using LabFusion.Network;
using LabFusion.Player;
using LabFusion.Senders;
using LabFusion.SDK.Gamemodes;
using LabFusion.UI.Popups;
using LabFusion.RPC;          // NetworkAssetSpawner
using LabFusion.Marrow.Pool;  // LocalAssetSpawner

using Il2CppSLZ.Marrow;
using Il2CppSLZ.Marrow.Warehouse;

using BoneLib;

using MelonLoader.Utils;

using UnityEngine;
using System.Text.Json;

namespace NoBoneDeal;

public class NoBoneDealGamemode : Gamemode
{
    public override string Title => "NoBoneDeal";

    public override string Author => "R5dir";

    public override string Description => "My try at porting 'No Big Deal' from roblox to Bonelab";
    public override Texture Logo => null;

    private static readonly string SpawnConfig = Path.Combine(MelonEnvironment.UserDataDirectory, "NoBoneDeal/Spawns.json");
    
    // --- Team and project barcodes — must match between Team objects and GamemodeMarkers ----------------
    private static readonly BoneTagReference RenettiTag = new("NoBoneDeal.Team.Renetti");
    private static readonly BoneTagReference HalfwelTag = new("NoBoneDeal.Team.Halfwel");
    private static readonly BoneTagReference BergmannTag = new("NoBoneDeal.Team.Bergmann");

    private readonly TeamManager _teamManager = new();
    public TeamManager TeamManager => _teamManager;
    private bool _autoAssignTeams = true;

    private readonly Team _RenettiTeam = new("Renetti");
    private readonly Team _HalfwelTeam = new("Halfwel");
    private readonly Team _BergmannTeam = new("Bergmann");

    // Stores spawn positions per team and project barcode
    private readonly Dictionary<string, List<Vector3>> _teamSpawnPoints = new();

    // Entity IDs of props spawned this round (useful because the debug button
    // can spawn several). Only populated on the host, since callbacks fire on the requester.
    private readonly List<ushort> _spawnedPropsEntityIds = new();

    // Bumped whenever a round/scene ends so late spawn callbacks know they're obsolete.
    private int _spawnGeneration;

    // --- Gamemode behaviour flags -------------------------------------------

    public override bool DisableDevTools => false;
    public override bool DisableSpawnGun => false;
    public override bool DisableManualUnragdoll => false;

    // --- Settings ------------------------------------------------------------

    public override GroupElementData CreateSettingsGroup()
    {
        var group = base.CreateSettingsGroup();

        var TeamSettings = new GroupElementData("Teams");

        // --- Existing auto-assign toggle ---
        var autoAssign = new BoolElementData()
        {
            Title = "Auto-Assign Teams",
            Value = _autoAssignTeams,
            OnValueChanged = enabled => _autoAssignTeams = enabled,
        };
        TeamSettings.AddElement(autoAssign);

        // --- NEW: Spawnpoint setting buttons ---
        var setRenetti = new FunctionElementData()
        {
            Title = "Set Renetti Spawn Here",
            OnPressed = () => SetSpawnPointForTeam("NoBoneDeal.Team.Renetti"),
        };
        TeamSettings.AddElement(setRenetti);

        var setHalfwel = new FunctionElementData()
        {
            Title = "Set Halfwel Spawn Here",
            OnPressed = () => SetSpawnPointForTeam("NoBoneDeal.Team.Halfwel"),
        };
        TeamSettings.AddElement(setHalfwel);

        var setBergmann = new FunctionElementData()
        {
            Title = "Set Bergmann Spawn Here",
            OnPressed = () => SetSpawnPointForTeam("NoBoneDeal.Team.Bergmann"),
        };
        TeamSettings.AddElement(setBergmann);

        var ConfigSettings = new GroupElementData("Config");
        
        var reloadConfig = new FunctionElementData()
        {
            Title = "Reload Spawn Config",
            OnPressed = () =>
            {
                LoadSpawnConfig();
                Notifier.Send(new Notification()
                {
                    Title = "Config Reloaded",
                    Message = "Spawn positions reloaded from config file.",
                    Type = NotificationType.INFORMATION,
                    ShowPopup = true,
                    PopupLength = 2f,
                });
            },
        };
        ConfigSettings.AddElement(reloadConfig);

        var clearSpawns = new FunctionElementData()
        {
            Title = "Clear All Spawns",
            OnPressed = () =>
            {
                _teamSpawnPoints.Clear();
                SaveSpawnConfig();
                Notifier.Send(new Notification()
                {
                    Title = "Spawns Cleared",
                    Message = "All custom spawnpoints removed and saved to config.",
                    Type = NotificationType.INFORMATION,
                    ShowPopup = true,
                    PopupLength = 2f,
                });
            },
        };
        ConfigSettings.AddElement(clearSpawns);

        var DebugSettings = new GroupElementData("Debug");
        
        var SpawnProj = new FunctionElementData()
        {
            Title = "SpawnProject",
            OnPressed = () =>
            {
                SpawnProject();
                Notifier.Send(new Notification()
                {
                    Title = "Project spawned",
                    Message = "Yep, im sure you can read :D",
                    Type = NotificationType.INFORMATION,
                    ShowPopup = true,
                    PopupLength = 2f,
                });
            },
        };
        DebugSettings.AddElement(SpawnProj);



        group.AddElement(TeamSettings);
        group.AddElement(ConfigSettings);
        group.AddElement(DebugSettings);
        return group;
    }

    // --- Gamemode lifecycle --------------------------------------------------

    public override void OnGamemodeRegistered() // Hook into Fusion events here (e.g. nametags, triggers).
    {
        LoadSpawnConfig();
        // Register TeamManager with this gamemode (required for events/sync)
        _teamManager.Register(this);

        // Register the 3 teams
        _teamManager.AddTeam(_RenettiTeam);
        _teamManager.AddTeam(_HalfwelTeam);
        _teamManager.AddTeam(_BergmannTeam);

        // Listen for team changes so we can respawn players
        _teamManager.OnAssignedToTeam += OnPlayerAssignedToTeam;
        _teamManager.OnRemovedFromTeam += OnPlayerRemovedFromTeam;
        
        NetworkPlayer.OnNetworkRigCreated += OnNetworkRigCreated;
    }

    public override void OnGamemodeUnregistered() // Unhook any events registered in OnGamemodeRegistered.
    {
        _teamManager.OnAssignedToTeam -= OnPlayerAssignedToTeam;
        _teamManager.OnRemovedFromTeam -= OnPlayerRemovedFromTeam;
        NetworkPlayer.OnNetworkRigCreated -= OnNetworkRigCreated;
        _teamManager.Unregister();
    }

    public override void OnGamemodeSelected() // Called when this gamemode is selected for the server (host only).
    {

    }

    public override void OnGamemodeDeselected() // Called when this gamemode is deselected.
    {
        
    }

    public override void OnGamemodeStarted()
    {
        base.OnGamemodeStarted();
        if (NetworkInfo.IsHost && _autoAssignTeams)
        {
            _teamManager.UnassignAllPlayers();
            _teamManager.AssignToRandomTeams();
        }

        if (NetworkInfo.IsHost)
        {
            Notifier.Send(new Notification()
            {
                ShowPopup = true,
                Title = "No Bone Deal",
                Message = "Start DEALING!",
                PopupLength = 3f,
                Type = NotificationType.INFORMATION,
            });   
        }
    }

    public override void OnGamemodeStopped()
    {
        base.OnGamemodeStopped();
        
        // Invalidate any spawn requests still in flight.
        _spawnGeneration++;
        
        if (NetworkInfo.IsHost)
        {
            _teamManager.UnassignAllPlayers();
            
            Notifier.Send(new Notification()
            {
                ShowPopup = true,
                Title = "No Bone Deal",
                Message = "No more deals",
                PopupLength = 3f,
                Type = NotificationType.INFORMATION,
            });
        }
        
        DespawnSpawnedProjects();
        GamemodeHelper.ResetSpawnPoints(); // Clear any custom spawnpoints
        _spawnedPropsEntityIds.Clear();
        DestroyMarkersForTeam(RenettiTag);
        DestroyMarkersForTeam(HalfwelTag);
        DestroyMarkersForTeam(BergmannTag);
    }

    public override void OnGamemodeReady() // Called when the gamemode is ready to start
    {
        
    }

    public override void OnGamemodeUnready() // Called when the gamemode is no longer ready.
    {
        
    }

    public override void OnMainSceneInitialized() // Called when the main scene is initialized.
    {
        
    }

    public override void OnLevelReady()
    {
        base.OnLevelReady();

        // Only the host needs to create markers; host will teleport everyone
        if (!NetworkInfo.IsHost)
            return;

        _spawnedPropsEntityIds.Clear(); //stale IDs shouldn't be kept across levels
        
        // Turn saved positions into GamemodeMarkers tagged with their team and objects
        foreach (var KeyValuePair in _teamSpawnPoints)
        {
            if (KeyValuePair.Value.Count > 0)
            {
                GamemodeHelper.CreateMarkers(KeyValuePair.Value.ToArray(), KeyValuePair.Key);
            }
        }

        // Spawn every player at their team's spawnpoint
        SpawnAllPlayersAtTeamSpawnpoints();
        SpawnProject();
    }
    
    protected override void OnPlayerJoined(PlayerID player) // Called when a player joins while the gamemode is running.
    {
        if (!NetworkInfo.IsHost || !_autoAssignTeams) return;

        // OnPlayerJoined fires before the joining player's rig exists,
        // so assign the team now and teleport later in OnNetworkRigCreated.
        _teamManager.AssignToSmallestTeam(player);
    }

    protected override void OnPlayerLeft(PlayerID player) // Called when a player leaves while the gamemode is running.
    {
        
    }

    private void OnNetworkRigCreated(NetworkPlayer networkPlayer, RigManager rigManager)
    {
        if (!NetworkInfo.IsHost || !IsStarted) return;
        if (_teamManager.GetPlayerTeam(networkPlayer.PlayerID) == null) return;

        SpawnPlayerAtTeamSpawnpoint(networkPlayer.PlayerID);
    }
    
    private void DestroyMarkersForTeam(BoneTagReference tag)
    {
        var markers = GamemodeMarker.FilterMarkers(tag).ToList(); // copy to avoid modifying during iteration
        foreach (var marker in markers)
        {
            UnityEngine.Object.Destroy(marker.gameObject);
        }
    }
    
    private void OnPlayerAssignedToTeam(PlayerID player, Team team) // Called whenever a player is assigned to a team (including late joiners)
    {
        if (player.IsMe || NetworkInfo.IsHost)
        {
            SpawnPlayerAtTeamSpawnpoint(player);
        }        
    }

    private void OnPlayerRemovedFromTeam(PlayerID player, Team team) // Optional: handle leaving a team
    {
        
    }
    
    /// <summary>
    /// Returns whether the gamemode can be started.
    /// </summary>
    public override bool CheckReadyConditions()
    {
        // Require at least 1 player (the host).
        return PlayerIDManager.PlayerIDs.Count >= 1;
    }

    /// <summary>
    /// Host-only: manually assign a specific player to a team.
    /// </summary>
    public void AssignPlayerToTeam(PlayerID player, string teamName)
    {
        if (!NetworkInfo.IsHost) return;

        Team team = teamName switch
        {
            "Renetti" => _RenettiTeam,
            "Halfwel" => _HalfwelTeam,
            "Bergmann" => _BergmannTeam,
            _ => null,
        };

        if (team != null)
        {
            _teamManager.TryAssignTeam(player, team);
        }
    }

    /// <summary>
    /// Saves the local player's current feet position as a spawnpoint for a team.
    /// </summary>
    private void SetSpawnPointForTeam(string teamBarcode)
    {
        if (!RigData.HasPlayer)
        {
            Notifier.Send(new Notification()
            {
                Title = "No Rig",
                Message = "Player rig not found. Are you in the main scene?",
                Type = NotificationType.ERROR,
                ShowPopup = true,
                PopupLength = 3f,
            });
            return;
        }

        // Get current player position (feet)
        var position = RigData.Refs.RigManager.physicsRig.feet.transform.position;

        if (!_teamSpawnPoints.ContainsKey(teamBarcode))
            _teamSpawnPoints[teamBarcode] = new List<Vector3>();

        _teamSpawnPoints[teamBarcode].Add(position);
        SaveSpawnConfig();

        Notifier.Send(new Notification()
        {
            Title = "Spawn Set",
            Message = $"Added {teamBarcode} spawn ({_teamSpawnPoints[teamBarcode].Count} total).",
            Type = NotificationType.INFORMATION,
            ShowPopup = true,
            PopupLength = 2f,
        });
    }

    /// <summary>
    /// Spawns a prop/crate with the given warehouse barcode at the specified position.
    /// </summary>
    /// <param name="barcode">The barcode of the prop to spawn (e.g. a Stapler barcode).</param>
    /// <param name="position">World position to spawn the prop at.</param>
    /// <param name="rotation">Rotation of the spawned prop.</param>
    public void SpawnPropAt(string barcode, Vector3 position, Quaternion rotation = default)
    {
        if (!NetworkInfo.IsHost) return; // host-only
        
        if (string.IsNullOrEmpty(barcode))
        {
            MelonLoader.MelonLogger.Warning($"failed to spawn prop 'barcode is null' at {position}");  
            return;
        }

        if (rotation.x == 0f && rotation.y == 0f && rotation.z == 0f && rotation.w == 0f)
        rotation = Quaternion.identity;
        
        var spawnable = LocalAssetSpawner.CreateSpawnable(barcode);
        LocalAssetSpawner.Register(spawnable);
        int generation = _spawnGeneration;

        NetworkAssetSpawner.Spawn(new NetworkAssetSpawner.SpawnRequestInfo()
        {
            Spawnable = spawnable,
            Position = position,
            Rotation = rotation,
            SpawnEffect = true,
            SpawnSource = EntitySource.Player,
            SpawnCallback = info =>
            {
                if (info.Entity == null)
                {
                    MelonLoader.MelonLogger.Warning($"Project '{barcode}' spawned without a network entity; cannot track/despawn it.");
                    return;
                }

                // Gamemode stopped (or stopped and restarted) while this spawn was in flight.
                if (generation != _spawnGeneration)
                {
                    if (NetworkInfo.HasServer)
                    {
                        NetworkAssetSpawner.Despawn(new NetworkAssetSpawner.DespawnRequestInfo()
                        {
                            EntityID = info.Entity.ID,
                            DespawnEffect = false,
                        });
                    }
                    return;
                }

                _spawnedPropsEntityIds.Add(info.Entity.ID);
                MelonLoader.MelonLogger.Msg($"Spawned networked prop '{barcode}' as entity {info.Entity.ID} at {position}");
            },
        });

        // Do NOT log "Spawned prop" here — Spawn() is asynchronous and returns void.
    }
    
    private void DespawnSpawnedProjects()
    {
        // During a disconnect there is no server to relay the despawn through;
        // the session teardown removes the props anyway.
        if (NetworkInfo.HasServer)
        {
            foreach (var entityId in _spawnedPropsEntityIds)
            {
                NetworkAssetSpawner.Despawn(new NetworkAssetSpawner.DespawnRequestInfo()
                {
                    EntityID = entityId,
                    DespawnEffect = false, // true if you want the despawn sparkle
                });
            }
        }

        _spawnedPropsEntityIds.Clear();
    }    
    
    private void SpawnAllPlayersAtTeamSpawnpoints()
    {
        if (!NetworkInfo.IsHost) return;

        foreach (var player in PlayerIDManager.PlayerIDs)
        {
            SpawnPlayerAtTeamSpawnpoint(player);
        }
    }

    private void SpawnPlayerAtTeamSpawnpoint(PlayerID player) // Teleports a player to a random spawnpoint for their team.
    {
        var team = _teamManager.GetPlayerTeam(player);
        if (team == null) return;

        BoneTagReference tag;
        if (team == _RenettiTeam)
            tag = RenettiTag;
        else if (team == _HalfwelTeam)
            tag = HalfwelTag;
        else if (team == _BergmannTeam)
            tag = BergmannTag;
        else return;

        var markers = GamemodeMarker.FilterMarkers(tag);
        if (markers.Count == 0) return;

        var marker = markers.GetRandom();
        var position = marker.transform.position;

        if (player.IsMe)
        {
            LocalPlayer.TeleportToPosition(position, Vector3.forward);
        }
        else if (NetworkInfo.IsHost && NetworkPlayerManager.TryGetPlayer(player, out var networkPlayer) && networkPlayer.HasRig)
        {
            PlayerSender.SendPlayerTeleport(player.SmallID, position);
        }
    }

    private void SpawnProject() //spawn project to random team
    {
        if(!NetworkInfo.IsHost) return;

        string barcode = "minecart.NoBigDealPack.Spawnable.Project";
        var team = _teamManager.GetRandomTeam();
        

        BoneTagReference tag;
        if (team == _RenettiTeam)
            tag = RenettiTag;
        else if (team == _HalfwelTeam)
            tag = HalfwelTag;
        else if (team == _BergmannTeam)
            tag = BergmannTag;
        else return;

        var markers = GamemodeMarker.FilterMarkers(tag);
        if (markers.Count == 0) return;

        var marker = markers.GetRandom();
        SpawnPropAt(barcode, marker.transform.position, marker.transform.rotation);
    }

    
    // --- Updates -------------------------------------------------------------

    protected override void OnUpdate()
    {

    }

    protected override void OnFixedUpdate()
    {
        
    }

    protected override void OnLateUpdate()
    {
        
    }

    // --- Config persistence ---
    private void LoadSpawnConfig()
    {
        _teamSpawnPoints.Clear();

        try
        {
            if (!File.Exists(SpawnConfig))
            {
                MelonLoader.MelonLogger.Msg("No spawn config found, starting fresh.");
                return;
            }

            var json = File.ReadAllText(SpawnConfig);
            var data = JsonSerializer.Deserialize<Dictionary<string, List<float[]>>>(json);

            if (data == null) return;

            foreach (var KeyValuePair in data)
            {
                var positions = new List<Vector3>();
                foreach (var arr in KeyValuePair.Value)
                {
                    if (arr.Length >= 3)
                        positions.Add(new Vector3(arr[0], arr[1], arr[2]));
                }

                if (positions.Count > 0)
                    _teamSpawnPoints[KeyValuePair.Key] = positions;
            }

            MelonLoader.MelonLogger.Msg($"Loaded spawn config from {SpawnConfig}");
        }
        catch (Exception e)
        {
            MelonLoader.MelonLogger.Warning($"Failed to load spawn config: {e.Message}");
        }
    }

    private void SaveSpawnConfig()
    {
        try
        {
            var dir = Path.GetDirectoryName(SpawnConfig);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            var data = new Dictionary<string, List<float[]>>();
            foreach (var KeyValuePair in _teamSpawnPoints)
            {
                var arrs = new List<float[]>();
                foreach (var pos in KeyValuePair.Value)
                    arrs.Add(new float[] { pos.x, pos.y, pos.z });
                data[KeyValuePair.Key] = arrs;
            }

            var json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(SpawnConfig, json);

            MelonLoader.MelonLogger.Msg($"Saved spawn config to {SpawnConfig}");
        }
        catch (Exception e)
        {
            MelonLoader.MelonLogger.Warning($"Failed to save spawn config: {e.Message}");
        }
    }
}
