using LabFusion.Entities;
using LabFusion.Menu.Data;
using LabFusion.Marrow.Integration; // GamemodeMarker, BoneTagReference
using LabFusion.Network;
using LabFusion.Player;
using LabFusion.SDK.Gamemodes;
using LabFusion.SDK.Gamemodes.Teams; // Team, TeamManager
using LabFusion.SDK.Points;
using LabFusion.SDK.Triggers;
using LabFusion.Utilities;
using LabFusion.UI.Popups;

using UnityEngine;

namespace NoBoneDeal.Gamemodes;

/// <summary>
/// A starter gamemode for Bonelab Fusion.
///
/// Gamemodes are discovered automatically by Fusion through
/// GamemodeRegistration.LoadGamemodes(assembly) in Mod.cs.
///
/// See LabFusion's built-in gamemodes (HideAndSeek, Deathmatch, etc.) for
/// more advanced examples involving teams, triggers, music, and points.
/// </summary>
public class NoBoneDeal : Gamemode
{
    public override string Title => "No Bone Deal";

    public override string Author => "R5dir";

    public override string Description => "My try at porting 'No Big Deal' from roblox to Bonelab";
    public override Texture Logo => null;

    // --- Team barcodes — must match between Team objects and GamemodeMarkers ----------------
    private static readonly BoneTagReference RenettiTag = new("NoBoneDeal.Team.Renetti");
    private static readonly BoneTagReference HalfwelTag = new("NoBoneDeal.Team.Halfwel");
    private static readonly BoneTagReference  BergmannTag = new("NoBoneDeal.Team.Bergmann");

    private readonly TeamManager _teamManager = new();
    public TeamManager TeamManager => _teamManager;

    private readonly Team _RenettiTeam = new("Renetti");
    private readonly Team _HalfwelTeam = new("Halfwel");
    private readonly Team _BergmannTeam = new("Bergmann");


    // --- Gamemode behaviour flags -------------------------------------------

    public override bool DisableDevTools => false;
    public override bool DisableSpawnGun => false;
    public override bool DisableManualUnragdoll => false;

    // --- Settings ------------------------------------------------------------

    public override GroupElementData CreateSettingsGroup()
    {
        var group = base.CreateSettingsGroup();

        var teamSettings = new GroupElementData("Teams");

        var autoAssign = new BoolElementData()
        {
            Title = "Auto-Assign Teams",
            Value = true,
            OnValueChanged = (v) => { /* stored if you want */ },
        };
        teamSettings.AddElement(autoAssign);

        group.AddElement(teamSettings);
        return group;
    }

    // --- Gamemode lifecycle --------------------------------------------------

    public override void OnGamemodeRegistered() // Hook into Fusion events here (e.g. nametags, triggers).
    {
        // Register TeamManager with this gamemode (required for events/sync)
        _teamManager.Register(this);

        // Register the 3 teams
        _teamManager.AddTeam(_RenettiTeam);
        _teamManager.AddTeam(_HalfwelTeam);
        _teamManager.AddTeam(_BergmannTeam);

        // Listen for team changes so we can respawn players
        _teamManager.OnAssignedToTeam += OnPlayerAssignedToTeam;
        _teamManager.OnRemovedFromTeam += OnPlayerRemovedFromTeam;
    }

    public override void OnGamemodeUnregistered() // Unhook any events registered in OnGamemodeRegistered.
    {
        _teamManager.OnAssignedToTeam -= OnPlayerAssignedToTeam;
        _teamManager.OnRemovedFromTeam -= OnPlayerRemovedFromTeam;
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

        if (NetworkInfo.IsHost)
        {
            _teamManager.AssignToRandomTeams(); // Assign every player to a random team
            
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

        GamemodeHelper.ResetSpawnPoints(); // Clear any custom spawnpoints
    }

    public override void OnGamemodeReady() // Called when the gamemode is ready to start
    {
        base.OnLevelReady();
        SpawnAllPlayersAtTeamSpawnpoints(); // Spawn every player at their team's spawnpoint after the level loads
    }

    public override void OnGamemodeUnready()
    {
        // Called when the gamemode is no longer ready.
    }

    public override void OnMainSceneInitialized()
    {
        // Called when the main scene is initialized.
    }

    public override void OnLevelReady()
    {
        // Called after the gamemode starts when the level has loaded.
    }

    protected override void OnPlayerJoined(PlayerID playerId)
    {
        // Called when a player joins while the gamemode is running.
    }

    protected override void OnPlayerLeft(PlayerID playerId)
    {
        // Called when a player leaves while the gamemode is running.
    }

    private void OnPlayerAssignedToTeam(PlayerID player, Team team) // Called whenever a player is assigned to a team (including late joiners)
    {
        if (player.IsMe) // Only spawn the local player immediately; others will be handled by host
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

    private void SpawnPlayerAtTeamSpawnpoint(PlayerID player) // Teleports a player to a random spawnpoint for their team.
    {
        var team = _teamManager.GetPlayerTeam(player);
        if (team == null) return;

        BoneTagReference tag = team switch
        {
            var t when t == _redTeam => RedTeamTag,
            var t when t == _blueTeam => BlueTeamTag,
            var t when t == _greenTeam => GreenTeamTag,
            _ => default,
        };

        var markers = GamemodeMarker.FilterMarkers(tag);
        if (markers.Count == 0) // No markers for this team — fall back to checkpoint
        {
            if (player.IsMe)
            {
                LocalPlayer.TeleportToCheckpoint();
            }
            return;
        }

        // Pick a random marker from this team's spawnpoints
        var marker = markers.GetRandom();
        var position = marker.transform.position;

        if (player.IsMe)
        {
            // Teleport local player
            LocalPlayer.TeleportToPosition(position, Vector3.forward);
        }
        else if (NetworkPlayerManager.TryGetPlayer(player, out var networkPlayer) && networkPlayer.HasRig)
        {
            // Teleport remote player (host only)
            networkPlayer.RigRefs.RigManager.TeleportToPosition(position, Vector3.forward, true);
        }
    }

    private void SpawnAllPlayersAtTeamSpawnpoints() // Host-only: spawns every player at their team's spawnpoint
    {
        if (!NetworkInfo.IsHost) return;

        foreach (var player in PlayerIDManager.PlayerIDs)
        {
            SpawnPlayerAtTeamSpawnpoint(player);
        }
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
}
