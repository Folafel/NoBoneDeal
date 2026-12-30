using LabFusion.Data;
using LabFusion.Entities;
using LabFusion.Utilities;
using LabFusion.Extensions;
using LabFusion.Menu.Data;
using LabFusion.Marrow.Integration; // GamemodeMarker, BoneTagReference
using LabFusion.Network;
using LabFusion.Player;
using LabFusion.Senders;
using LabFusion.SDK.Gamemodes;
using LabFusion.UI.Popups;

using Il2CppSLZ.Marrow;
using Il2CppSLZ.Marrow.Warehouse;

using BoneLib;

using MelonLoader.Utils;

using UnityEngine;
using System.Text.Json;

using NoBoneDeal.Spawning;
using NoBoneDeal.Store;
using NoBoneDeal.Rounds;


namespace NoBoneDeal.Gamemodes;

public class NoBoneDealGamemode : Gamemode
{
    public static NoBoneDealGamemode Instance { get; private set; }

    public override string Title => "NoBoneDeal";
    public override string Author => "R5dir";

    public override string Description => "My try at porting 'No Big Deal' from roblox to Bonelab";
    public override Texture Logo => null;

    private static readonly string SpawnConfig = Path.Combine(MelonEnvironment.UserDataDirectory, "NoBoneDeal/Spawns.json");

    // --- Spawn / team barcodes — must match between Team objects and GamemodeMarkers ----
    private const string RenettiKey = "NoBoneDeal.Team.Renetti";
    private const string HalfwelKey = "NoBoneDeal.Team.Halfwel";
    private const string BergmannKey = "NoBoneDeal.Team.Bergmann";
    private const string DeadDropKey = "NoBoneDeal.DeadDrop";

    // --- No Big Deal avatar crate barcodes (from minecart.NoBigDealPack) -----
    private const string RenettiAvatar = "minecart.NoBigDealPack.Avatar.Renetti";
    private const string HalfwelAvatar = "minecart.NoBigDealPack.Avatar.Halfwell";
    private const string BergmannAvatar = "minecart.NoBigDealPack.Avatar.Bergmann";
    private const string SpectatorAvatar = "minecart.NoBigDealPack.Avatar.Alamont";

    public const string SpectateRequest = "Spectate";

    private static readonly BoneTagReference RenettiTag = new(RenettiKey);
    private static readonly BoneTagReference HalfwelTag = new(HalfwelKey);
    private static readonly BoneTagReference BergmannTag = new(BergmannKey);
    private static readonly BoneTagReference DeadDropTag = new(DeadDropKey);

    private readonly TeamManager _teamManager = new();
    public TeamManager TeamManager => _teamManager;
    private bool _autoAssignTeams = true;

    private readonly Team _RenettiTeam = new("Renetti");
    private readonly Team _HalfwelTeam = new("Halfwel");
    private readonly Team _BergmannTeam = new("Bergmann");

    // Stores spawn positions per team (and dead-drop locations).
    private readonly Dictionary<string, List<Vector3>> _teamSpawnPoints = new();

    // --- Gamemode behaviour flags -------------------------------------------

    public override bool DisableDevTools => false;
    public override bool DisableSpawnGun => false;
    public override bool DisableManualUnragdoll => false;

    // --- No Big Deal rule constants -----------------------------------------

    private const int TotalRounds = RoundInfo.TotalRounds; // Monday-Friday
    private const int MaxPlayersPerTeam = 5;               // 3 companies x 5 = 15 players

    private const int StartingPoints = 800;
    private const int ProjectProfit = 3000;                // winner's cut from the project
    private const int SurvivalCut = 500;                   // small cut for surviving the day

    private const float IntermissionSeconds = 60f;         // 1:00 team selection
    private const float NegotiationSeconds = 150f;         // 2:30 buy / plan, PvP off
    private const float DaySeconds = 600f;                 // 10:00 mission, PvP on
    private const float EndingSeconds = 30f;               // 0:30 wrap-up

    // After 08:00 remaining, if 60% of living players are in their own HQ,
    // the rest of the day runs twice as fast.
    private const float DayAccelerationAfterSeconds = 120f;
    private const float DayAccelerationMultiplier = 2f;
    private const int SpawnAccelerationPercent = 60;
    private const float SpawnRoomRadius = 12f;
    private const float DayEarlyEndGraceSeconds = 5f; // let the Day phase start / revives settle

    // Authoritative on the host, mirrored on clients.
    private RoundSnapshot _roundState;
    private float _phaseEndsAt;      // real-time deadline; local HUD can use GetSecondsRemaining()
    private float _timerSpeed = 1f;  // 1 normally, DayAccelerationMultiplier while accelerated
    private bool _stopRequested;
    private string _appliedAvatarOverride;

    // Host-only match bookkeeping.
    private readonly Dictionary<string, int> _roundWins = new();
    private bool _dayAccelerated;
    private int _dayStartedTeamCount;

    public bool CanPurchaseNow => !IsStarted || _roundState?.Phase == RoundPhase.Negotiation;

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

        // --- Spawnpoint setting buttons ---
        var setRenetti = new FunctionElementData()
        {
            Title = "Set Renetti Spawn Here",
            OnPressed = () => SetSpawnPointForTeam(RenettiKey),
        };
        TeamSettings.AddElement(setRenetti);

        var setHalfwel = new FunctionElementData()
        {
            Title = "Set Halfwel Spawn Here",
            OnPressed = () => SetSpawnPointForTeam(HalfwelKey),
        };
        TeamSettings.AddElement(setHalfwel);

        var setBergmann = new FunctionElementData()
        {
            Title = "Set Bergmann Spawn Here",
            OnPressed = () => SetSpawnPointForTeam(BergmannKey),
        };
        TeamSettings.AddElement(setBergmann);

        var setDeadDrop = new FunctionElementData()
        {
            Title = "Set Dead Drop Spawn Here",
            OnPressed = () => SetSpawnPointForTeam(DeadDropKey),
        };
        TeamSettings.AddElement(setDeadDrop);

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
        base.OnGamemodeRegistered();

        Instance = this;

        LoadSpawnConfig();
        // Register TeamManager with this gamemode (required for events/sync)
        _teamManager.Register(this);

        // Register the 3 teams
        _teamManager.AddTeam(_RenettiTeam);
        _teamManager.AddTeam(_HalfwelTeam);
        _teamManager.AddTeam(_BergmannTeam);

        // Listen for team changes so we can notify and respawn players
        _teamManager.OnAssignedToTeam += OnPlayerAssignedToTeam;
        _teamManager.OnRemovedFromTeam += OnPlayerRemovedFromTeam;

        NetworkPlayer.OnNetworkRigCreated += OnNetworkRigCreated;
        PlayerID.OnMetadataChangedEvent += OnPlayerMetadataChanged;
    }

    public override void OnGamemodeUnregistered() // Unhook any events registered in OnGamemodeRegistered.
    {
        base.OnGamemodeUnregistered();

        if (Instance == this)
            Instance = null;

        ClearLocalAvatarOverride();

        _teamManager.OnAssignedToTeam -= OnPlayerAssignedToTeam;
        _teamManager.OnRemovedFromTeam -= OnPlayerRemovedFromTeam;
        NetworkPlayer.OnNetworkRigCreated -= OnNetworkRigCreated;
        PlayerID.OnMetadataChangedEvent -= OnPlayerMetadataChanged;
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

        // Every client resets its own local wallet once per match.
        // Unspent money then carries over between days.
        PointsWallet.Reset();
        PointsWallet.Add(StartingPoints);

        _roundState = null;
        _phaseEndsAt = 0f;
        _timerSpeed = 1f;
        _stopRequested = false;
        _dayAccelerated = false;
        _dayStartedTeamCount = 0;

        LocalControls.LockedMovement = false;
        LocalControls.DisableSlowMo = true;

        if (!NetworkInfo.IsHost) return;

        _roundWins.Clear();

        if (_autoAssignTeams)
        {
            _teamManager.UnassignAllPlayers();
            AssignPlayersToTeamsCapped();
        }

        Notifier.Send(new Notification()
        {
            ShowPopup = true,
            Title = "No Bone Deal",
            Message = "Workweek starting: 5 days, Monday to Friday.",
            PopupLength = 3f,
            Type = NotificationType.INFORMATION,
        });
    }

    public override void OnGamemodeStopped()
    {
        base.OnGamemodeStopped();

        LocalControls.LockedMovement = false;
        LocalControls.DisableSlowMo = false;

        ClearLocalAvatarOverride();

        _stopRequested = false;
        _roundState = null;
        _phaseEndsAt = 0f;
        _timerSpeed = 1f;
        _dayAccelerated = false;
        _dayStartedTeamCount = 0;

        // Every client owns the store props it spawned, so every client
        // has to request despawn of its own purchases.
        PropSpawner.DespawnStoreProps();

        PointsWallet.Reset();

        if (NetworkInfo.IsHost)
        {
            _teamManager.UnassignAllPlayers();

            PropSpawner.DespawnRoundProps();
            _roundWins.Clear();

            Notifier.Send(new Notification()
            {
                ShowPopup = true,
                Title = "No Bone Deal",
                Message = "No more deals",
                PopupLength = 3f,
                Type = NotificationType.INFORMATION,
            });
        }

        PropSpawner.ClearRoundTracking();

        GamemodeHelper.ResetSpawnPoints();
        DestroyMarkersForTeam(RenettiTag);
        DestroyMarkersForTeam(HalfwelTag);
        DestroyMarkersForTeam(BergmannTag);
        DestroyMarkersForTeam(DeadDropTag);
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

        PropSpawner.ClearRoundTracking();

        if (!NetworkInfo.IsHost) return;

        foreach (var pair in _teamSpawnPoints)
        {
            if (pair.Value.Count > 0)
                GamemodeHelper.CreateMarkers(pair.Value.ToArray(), pair.Key);
        }

        // If the level loads while a match is running, restart the current
        // day at Intermission instead of skipping ahead.
        if (_roundState != null && _roundState.Phase == RoundPhase.MatchOver)
            return;

        int roundNumber = _roundState?.RoundNumber ?? 1;
        if (roundNumber < 1) roundNumber = 1;
        if (roundNumber > TotalRounds) roundNumber = TotalRounds;
        StartRound(roundNumber);
    }

    protected override void OnPlayerJoined(PlayerID player) // Called when a player joins while the gamemode is running.
    {
        if (!NetworkInfo.IsHost || !_autoAssignTeams) return;
        if (!IsStarted || _roundState == null || _roundState.Phase == RoundPhase.MatchOver) return;

        // OnPlayerJoined fires before the joining player's rig exists,
        // so assign the team now and teleport later in OnNetworkRigCreated.
        Team team = GetSmallestTeamWithSpace();
        if (team != null)
            _teamManager.TryAssignTeam(player, team);
    }

    protected override void OnPlayerLeft(PlayerID player) // Called when a player leaves while the gamemode is running.
    {
        if (!NetworkInfo.IsHost) return;

        _teamManager.TryUnassignTeam(player);
    }

    private void OnNetworkRigCreated(NetworkPlayer networkPlayer, RigManager rigManager)
    {
        if (!NetworkInfo.IsHost || !IsStarted || _roundState == null) return;
        if (_roundState.Phase == RoundPhase.MatchOver) return;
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

    // --- Team selection / handling ------------------------------------------

    public void RequestTeamChange(string request)
    {
        if (!IsStarted || _roundState == null)
        {
            SendLocalNotification("No Bone Deal", "No match is running.");
            return;
        }

        if (_roundState.Phase != RoundPhase.Intermission)
        {
            SendLocalNotification("Team Selection", "Companies can only be changed during Intermission.");
            return;
        }

        if (string.IsNullOrWhiteSpace(request))
            request = SpectateRequest;

        if (NetworkInfo.IsHost)
        {
            HostHandleTeamRequest(PlayerIDManager.LocalID, request);
            return;
        }

        // Clients send a request through their synced player metadata.
        // The host listens for it in OnPlayerMetadataChanged.
        LocalPlayer.Metadata.Metadata.TrySetMetadata(RoundKeys.TeamRequest, request);
        SendLocalNotification("Team Selection", $"Requested: {request} (max {MaxPlayersPerTeam} per company).");
    }

    private void OnPlayerMetadataChanged(PlayerID player, string key, string value)
    {
        if (!NetworkInfo.IsHost || key != RoundKeys.TeamRequest) return;

        HostHandleTeamRequest(player, value);
    }

    private void HostHandleTeamRequest(PlayerID player, string request)
    {
        if (!NetworkInfo.IsHost || player == null || !IsStarted) return;
        if (_roundState == null || _roundState.Phase != RoundPhase.Intermission) return;
        if (string.IsNullOrWhiteSpace(request)) return;

        if (request == SpectateRequest)
        {
            if (_teamManager.GetPlayerTeam(player) != null)
                _teamManager.TryUnassignTeam(player);
            return;
        }

        Team target = _teamManager.GetTeamByName(request);
        if (target == null) return;

        Team current = _teamManager.GetPlayerTeam(player);
        if (current == target) return;
        if (target.PlayerCount >= MaxPlayersPerTeam) return;

        _teamManager.TryAssignTeam(player, target);
    }

    private Team GetSmallestTeamWithSpace()
    {
        Team best = null;
        int lowest = MaxPlayersPerTeam;

        foreach (var team in _teamManager.Teams)
        {
            if (team.PlayerCount < lowest)
            {
                lowest = team.PlayerCount;
                best = team;
            }
        }

        return best;
    }

    private void AssignPlayersToTeamsCapped()
    {
        if (!NetworkInfo.IsHost) return;

        var players = new List<PlayerID>(PlayerIDManager.PlayerIDs);
        players.Shuffle();

        var teams = new List<Team>(_teamManager.Teams);
        teams.Shuffle();

        if (teams.Count == 0) return;

        int maxTotal = teams.Count * MaxPlayersPerTeam;
        int assigned = 0;

        foreach (var player in players)
        {
            if (player == null) continue;
            if (assigned >= maxTotal) break;

            // Round-robin over shuffled teams: with 3 teams this puts at most 5
            // players on each company and leaves any extra players spectating.
            Team team = teams[assigned % teams.Count];
            if (_teamManager.TryAssignTeam(player, team))
                assigned++;
        }
    }

    private void OnPlayerAssignedToTeam(PlayerID player, Team team) // Called whenever a player is assigned to a team (including late joiners)
    {
        if (player.IsMe)
        {
            SendLocalNotification("Company Assigned", $"You represent {team.TeamName}.");
        }

        // Only the host picks the random spawn point and teleports, so host and
        // client never roll different markers for the same player.
        if (NetworkInfo.IsHost && IsStarted && _roundState != null && _roundState.Phase != RoundPhase.MatchOver)
            SpawnPlayerAtTeamSpawnpoint(player);
    }

    private void OnPlayerRemovedFromTeam(PlayerID player, Team team) // Optional: handle leaving a team
    {
        if (player.IsMe && IsStarted && _roundState != null)
            SendLocalNotification("Spectating", "Choose a company during Intermission to join the next day.");
    }

    public override bool CheckReadyConditions()
    {
        // Require at least 1 player (the host).
        return PlayerIDManager.PlayerIDs.Count >= 1;
    }

    public override bool CanAttack(PlayerID player)
    {
        if (!IsStarted || _roundState == null)
            return true;

        // No PvP in Intermission, Negotiation, Ending, or after MatchOver.
        if (_roundState.Phase != RoundPhase.Day)
            return false;

        Team localTeam = _teamManager.GetLocalTeam();
        Team targetTeam = _teamManager.GetPlayerTeam(player);

        // Spectators cannot attack or be attacked, and teammates cannot hurt each other.
        if (localTeam == null || targetTeam == null)
            return false;

        return localTeam != targetTeam;
    }

    // --- Updates -------------------------------------------------------------

    protected override void OnUpdate()
    {
        base.OnUpdate();

        // Runs on every client: keeps the local avatar in sync with the
        // player's company, spectator state, and alive/dead state.
        UpdateLocalAvatar();

        if (!IsStarted || !NetworkInfo.IsHost || _roundState == null)
            return;

        if (Time.time >= _phaseEndsAt)
        {
            switch (_roundState.Phase)
            {
                case RoundPhase.Intermission:
                    StartNegotiationPhase();
                    break;

                case RoundPhase.Negotiation:
                    StartDayPhase();
                    break;

                case RoundPhase.Day:
                    EndRound(null); // timer ran out = draw
                    break;

                case RoundPhase.Ending:
                    StartRound(_roundState.RoundNumber + 1);
                    break;

                case RoundPhase.MatchOver:
                    if (!_stopRequested)
                    {
                        _stopRequested = true;
                        GamemodeManager.StopGamemode();
                    }
                    break;
            }
            return;
        }

        if (_roundState.Phase == RoundPhase.Day)
        {
            if (!_dayAccelerated)
                CheckSpawnAcceleration();

            if (_roundState.Phase == RoundPhase.Day)
                CheckEarlyEliminationWin();
        }
    }

    protected override void OnFixedUpdate()
    {

    }

    protected override void OnLateUpdate()
    {

    }

    // --- Custom functions -------------------------------------------------

    public void AssignPlayerToTeam(PlayerID player, string teamName) //Host-only: manually assign a specific player to a team.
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

    // Saves the local player's current feet position as a spawnpoint for a team.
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

    private static BoneTagReference GetTeamTag(Team team, Team renetti, Team halfwel, Team bergmann)
    {
        if (team == renetti) return RenettiTag;
        if (team == halfwel) return HalfwelTag;
        if (team == bergmann) return BergmannTag;
        return null;
    }

    private static string GetTeamSpawnKey(Team team)
    {
        if (team == null) return null;

        return team.TeamName switch
        {
            "Renetti" => RenettiKey,
            "Halfwel" => HalfwelKey,
            "Bergmann" => BergmannKey,
            _ => null,
        };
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
        if (!NetworkInfo.IsHost) return;

        var team = _teamManager.GetPlayerTeam(player);
        if (team == null) return;

        BoneTagReference tag = GetTeamTag(team, _RenettiTeam, _HalfwelTeam, _BergmannTeam);
        if (tag == null) return;

        var markers = GamemodeMarker.FilterMarkers(tag);
        if (markers.Count == 0) return;

        var marker = markers.GetRandom();
        var position = marker.transform.position;

        if (player.IsMe)
        {
            LocalPlayer.TeleportToPosition(position, Vector3.forward);
        }
        else if (NetworkPlayerManager.TryGetPlayer(player, out var networkPlayer) && networkPlayer.HasRig)
        {
            PlayerSender.SendPlayerTeleport(player.SmallID, position);
        }
    }

    private void SpawnProject()
    {
        if (!NetworkInfo.IsHost) return;

        const string barcode = "minecart.NoBigDealPack.Spawnable.Project";

        bool deadDrop = _roundState?.IsDeadDrop ?? false;
        GamemodeMarker marker = null;

        if (deadDrop)
        {
            var deadDropMarkers = GamemodeMarker.FilterMarkers(DeadDropTag);
            if (deadDropMarkers.Count > 0)
            {
                marker = deadDropMarkers.GetRandom();
            }
            else
            {
                MelonLoader.MelonLogger.Warning("Friday dead drop has no dead drop markers; falling back to a team spawn point.");
            }
        }

        if (marker == null)
        {
            var teams = new List<Team>(_teamManager.Teams);
            teams.Shuffle();

            foreach (var team in teams)
            {
                BoneTagReference tag = GetTeamTag(team, _RenettiTeam, _HalfwelTeam, _BergmannTeam);
                if (tag == null) continue;

                var markers = GamemodeMarker.FilterMarkers(tag);
                if (markers.Count == 0) continue;

                marker = markers.GetRandom();
                break;
            }
        }

        if (marker == null) return;

        PropSpawner.Spawn(barcode, marker.transform.position, marker.transform.rotation, PropLifetime.Round);
    }

    // --- Round system --------------------------------------------------------

    private void StartRound(int roundNumber)
    {
        if (!NetworkInfo.IsHost) return;

        // Safety cleanup; store props should already have been removed at Ending.
        PropSpawner.DespawnRoundProps();

        _dayAccelerated = false;
        _dayStartedTeamCount = 0;

        HostSetRoundState(new RoundSnapshot()
        {
            Phase = RoundPhase.Intermission,
            RoundNumber = roundNumber,
            TotalRounds = TotalRounds,
            SecondsRemaining = IntermissionSeconds,
            TimerAccelerated = false,
            WinnerTeam = null,
            RoundWins = new Dictionary<string, int>(_roundWins),
            Mission = RoundInfo.GetMission(roundNumber),
            IsDeadDrop = RoundInfo.IsFriday(roundNumber),
        });

        // Let clients receive Intermission, revive locally, then teleport them.
        int round = roundNumber;
        DelayUtilities.InvokeDelayed(() =>
        {
            if (!NetworkInfo.IsHost || !IsStarted || _roundState == null) return;
            if (_roundState.Phase != RoundPhase.Intermission || _roundState.RoundNumber != round) return;

            SpawnAllPlayersAtTeamSpawnpoints();
        }, 20);
    }

    private void StartNegotiationPhase()
    {
        if (!NetworkInfo.IsHost || _roundState == null) return;

        HostSetRoundState(CreateCurrentState(RoundPhase.Negotiation, NegotiationSeconds));

        int round = _roundState.RoundNumber;
        DelayUtilities.InvokeDelayed(() =>
        {
            if (!NetworkInfo.IsHost || !IsStarted || _roundState == null) return;
            if (_roundState.Phase != RoundPhase.Negotiation || _roundState.RoundNumber != round) return;

            // Make sure players who switched company are at the right HQ.
            SpawnAllPlayersAtTeamSpawnpoints();
        }, 15);
    }

    private void StartDayPhase()
    {
        if (!NetworkInfo.IsHost || _roundState == null) return;

        _dayAccelerated = false;
        _dayStartedTeamCount = 0;

        foreach (var team in _teamManager.Teams)
        {
            if (team.PlayerCount > 0)
                _dayStartedTeamCount++;
        }

        HostSetRoundState(CreateCurrentState(RoundPhase.Day, DaySeconds));

        SpawnProject();
    }

    public void EndRound(Team winner) // host-only entry point for every win condition
    {
        if (!NetworkInfo.IsHost || _roundState == null || _roundState.Phase != RoundPhase.Day)
            return;

        string winnerName = winner?.TeamName;

        if (!string.IsNullOrEmpty(winnerName))
        {
            _roundWins.TryGetValue(winnerName, out int wins);
            _roundWins[winnerName] = wins + 1;
        }

        bool matchOver = _roundState.RoundNumber >= TotalRounds;

        // Removes the Project and any other Round-lifetime props.
        PropSpawner.DespawnRoundProps();

        RoundPhase nextPhase = matchOver ? RoundPhase.MatchOver : RoundPhase.Ending;
        HostSetRoundState(CreateCurrentState(nextPhase, EndingSeconds, winnerName));
    }

    private RoundSnapshot CreateCurrentState(RoundPhase phase, float secondsRemaining,
        string winnerTeam = null, bool timerAccelerated = false)
    {
        RoundSnapshot current = _roundState;
        int roundNumber = current?.RoundNumber ?? 1;

        return new RoundSnapshot()
        {
            Phase = phase,
            RoundNumber = roundNumber,
            TotalRounds = TotalRounds,
            SecondsRemaining = secondsRemaining,
            TimerAccelerated = timerAccelerated,
            WinnerTeam = winnerTeam,
            RoundWins = new Dictionary<string, int>(_roundWins),
            Mission = current?.Mission ?? RoundInfo.GetMission(roundNumber),
            IsDeadDrop = current?.IsDeadDrop ?? RoundInfo.IsFriday(roundNumber),
        };
    }

    private void HostSetRoundState(RoundSnapshot state)
    {
        ApplyRoundState(state);
        Metadata.TrySetMetadata(RoundKeys.State, JsonSerializer.Serialize(state));
    }

    private void ApplyRoundState(RoundSnapshot state)
    {
        RoundSnapshot previous = _roundState;

        bool phaseOrRoundChanged = previous == null
            || previous.Phase != state.Phase
            || previous.RoundNumber != state.RoundNumber;

        bool acceleratedChanged = previous != null
            && previous.Phase == state.Phase
            && !previous.TimerAccelerated
            && state.TimerAccelerated;

        bool timerChanged = previous == null
            || previous.Phase != state.Phase
            || previous.RoundNumber != state.RoundNumber
            || previous.TimerAccelerated != state.TimerAccelerated
            || !Mathf.Approximately(previous.SecondsRemaining, state.SecondsRemaining);

        _roundState = state;

        if (timerChanged)
        {
            _timerSpeed = state.TimerAccelerated ? DayAccelerationMultiplier : 1f;
            _phaseEndsAt = Time.time + Mathf.Max(0f, state.SecondsRemaining) / _timerSpeed;
        }

        if (phaseOrRoundChanged)
            OnRoundPhaseChanged(previous, state);

        if (acceleratedChanged)
            OnDayTimerAccelerated();
    }

    protected override void OnMetadataChanged(string key, string value)
    {
        base.OnMetadataChanged(key, value);

        // Host already applied its own state directly; ignore the loopback echo.
        if (key != RoundKeys.State || NetworkInfo.IsHost || string.IsNullOrEmpty(value))
            return;

        if (!IsStarted)
            return;

        try
        {
            var state = JsonSerializer.Deserialize<RoundSnapshot>(value);
            if (state != null)
                ApplyRoundState(state);
        }
        catch (JsonException e)
        {
            MelonLoader.MelonLogger.Warning($"Failed to read round state: {e.Message}");
        }
    }

    private void OnRoundPhaseChanged(RoundSnapshot previous, RoundSnapshot current)
    {
        // Movement is left free in every phase so players can walk around their
        // HQ and plan during Intermission / Negotiation; only PvP is restricted.
        LocalControls.LockedMovement = false;

        // Purchased gear only lasts for the current day.
        if (current.Phase == RoundPhase.Intermission
            || current.Phase == RoundPhase.Ending
            || current.Phase == RoundPhase.MatchOver)
        {
            PropSpawner.DespawnStoreProps();
        }

        string dayName = RoundInfo.GetDayName(current.RoundNumber);

        switch (current.Phase)
        {
            case RoundPhase.Intermission:
                ReviveLocalPlayerIfDead();
                UpdateLocalAvatar();
                SendLocalNotification(
                    $"{dayName} — Intermission (1:00)",
                    "Choose your company in the No Bone Deal > Team menu (max 5 each), or spectate.");
                break;

            case RoundPhase.Negotiation:
                ReviveLocalPlayerIfDead();
                UpdateLocalAvatar();
                SendLocalNotification(
                    $"{dayName} — Negotiation (2:30)",
                    "Buy gear in the Store and plan with your company. PvP is disabled.");
                break;

            case RoundPhase.Day:
                ReviveLocalPlayerIfDead();
                UpdateLocalAvatar();
                SendLocalNotification(
                    $"{dayName} — Day (10:00)",
                    $"{current.Mission} PvP is now enabled!");
                break;

            case RoundPhase.Ending:
            case RoundPhase.MatchOver:
                int earned = 0;
                if (previous?.Phase == RoundPhase.Day)
                    earned = AwardRoundPoints(current);

                string winner = string.IsNullOrEmpty(current.WinnerTeam) ? "Nobody (draw)" : current.WinnerTeam;
                string pointsLine = earned > 0 ? $" You earned {earned} pts." : "";

                if (current.Phase == RoundPhase.MatchOver)
                {
                    SendLocalNotification(
                        "Workweek Over",
                        $"Friday winner: {winner}.{pointsLine}\n{BuildTally(current.RoundWins)}",
                        6f);
                }
                else
                {
                    SendLocalNotification(
                        $"{dayName} — Ending (0:30)",
                        $"Round winner: {winner}.{pointsLine}",
                        4f);
                }
                break;
        }
    }

    private void OnDayTimerAccelerated()
    {
        SendLocalNotification(
            "Day Timer Accelerated",
            "Most players are still in their company HQ — the rest of the day is running faster!",
            3f);
    }

    private int AwardRoundPoints(RoundSnapshot state)
    {
        // Local wallet only: every client can decide its own reward from synced state.
        var localTeam = _teamManager.GetLocalTeam();
        if (localTeam == null) return 0; // spectators do not profit

        int reward = 0;

        if (!string.IsNullOrEmpty(state.WinnerTeam) && localTeam.TeamName == state.WinnerTeam)
            reward += ProjectProfit;

        // Approximation of the "survived the day" cut from the original game.
        if (IsLocalPlayerAlive())
            reward += SurvivalCut;

        if (reward > 0)
            PointsWallet.Add(reward);

        return reward;
    }

    private static string BuildTally(Dictionary<string, int> wins)
    {
        if (wins == null || wins.Count == 0) return "";

        var parts = new List<string>();
        foreach (var pair in wins)
            parts.Add($"{pair.Key}: {pair.Value}");

        return "Round wins — " + string.Join(", ", parts);
    }

    private static void SendLocalNotification(string title, string message, float popupLength = 3f)
    {
        Notifier.Send(new Notification()
        {
            ShowPopup = true,
            Title = title,
            Message = message,
            PopupLength = popupLength,
            Type = NotificationType.INFORMATION,
        });
    }

    public float GetSecondsRemaining()
    {
        if (_roundState == null) return 0f;
        return Mathf.Max(0f, (_phaseEndsAt - Time.time) * _timerSpeed);
    }

    private static void ReviveLocalPlayerIfDead()
    {
        if (!RigData.HasPlayer) return;

        var rig = RigData.Refs.RigManager;
        if (rig == null || rig.health == null) return;

        if (!rig.health.alive)
            rig.health.Respawn();      // Fusion patches this and syncs the RESPAWN action
        else
            LocalHealth.SetFullHealth();
    }

    private static bool IsLocalPlayerAlive()
    {
        if (!RigData.HasPlayer) return false;
        var health = RigData.Refs.Health;
        return health != null && health.alive;
    }

    // --- Team avatars --------------------------------------------------------

    private static string GetTeamAvatarBarcode(Team team)
    {
        if (team == null) return null;

        return team.TeamName switch
        {
            "Renetti" => RenettiAvatar,
            "Halfwel" => HalfwelAvatar,
            "Bergmann" => BergmannAvatar,
            _ => null,
        };
    }

    private void UpdateLocalAvatar()
    {
        if (!IsStarted || _roundState == null)
        {
            ClearLocalAvatarOverride();
            return;
        }

        // Wait until the local rig and avatar have finished loading.
        if (!RigData.HasPlayer || string.IsNullOrEmpty(LocalAvatar.AvatarBarcode))
            return;

        Team localTeam = _teamManager.GetLocalTeam();

        // Living company members wear their company avatar; spectators and
        // dead players wear the Alamont avatar until they revive.
        string desired = IsLocalPlayerAlive()
            ? GetTeamAvatarBarcode(localTeam)
            : null;

        if (string.IsNullOrEmpty(desired))
            desired = SpectatorAvatar;

        if (_appliedAvatarOverride == desired && LocalAvatar.AvatarOverride == desired)
            return;

        _appliedAvatarOverride = desired;
        LocalAvatar.AvatarOverride = desired;
    }

    private void ClearLocalAvatarOverride()
    {
        if (_appliedAvatarOverride == null) return;

        _appliedAvatarOverride = null;
        LocalAvatar.AvatarOverride = null;
    }

    private static bool IsPlayerAlive(PlayerID player)
    {
        if (player == null) return false;

        if (player.IsMe)
            return IsLocalPlayerAlive();

        if (NetworkPlayerManager.TryGetPlayer(player, out var networkPlayer)
            && networkPlayer.HasRig
            && networkPlayer.RigRefs.Health != null)
        {
            return networkPlayer.RigRefs.Health.alive;
        }

        return false;
    }

    private static bool TryGetPlayerPosition(PlayerID player, out Vector3 position)
    {
        position = default;

        if (player == null) return false;

        if (player.IsMe)
        {
            if (!RigData.HasPlayer || RigData.Refs.Head == null) return false;
            position = RigData.Refs.Head.position;
            return true;
        }

        if (NetworkPlayerManager.TryGetPlayer(player, out var networkPlayer)
            && networkPlayer.HasRig
            && networkPlayer.RigRefs.Head != null)
        {
            position = networkPlayer.RigRefs.Head.position;
            return true;
        }

        return false;
    }

    private bool IsPlayerInOwnSpawnRoom(PlayerID player, Team team)
    {
        if (!TryGetPlayerPosition(player, out var position)) return false;

        string key = GetTeamSpawnKey(team);
        if (key == null || !_teamSpawnPoints.TryGetValue(key, out var spawnPoints))
            return false;

        float radiusSqr = SpawnRoomRadius * SpawnRoomRadius;
        foreach (var spawnPoint in spawnPoints)
        {
            if ((position - spawnPoint).sqrMagnitude <= radiusSqr)
                return true;
        }

        return false;
    }

    private void CheckSpawnAcceleration()
    {
        if (!NetworkInfo.IsHost || _roundState == null || _roundState.Phase != RoundPhase.Day || _dayAccelerated)
            return;

        float elapsed = DaySeconds - GetSecondsRemaining();
        if (elapsed < DayAccelerationAfterSeconds)
            return;

        int active = 0;
        int inSpawn = 0;

        foreach (var team in _teamManager.Teams)
        {
            foreach (byte smallId in team.Players)
            {
                var player = PlayerIDManager.GetPlayerID(smallId);
                if (player == null || !IsPlayerAlive(player)) continue;

                active++;
                if (IsPlayerInOwnSpawnRoom(player, team))
                    inSpawn++;
            }
        }

        if (active <= 0) return;

        // ceil(active * 60 / 100) using integer math to avoid float rounding issues.
        int required = (active * SpawnAccelerationPercent + 99) / 100;
        if (inSpawn < required) return;

        _dayAccelerated = true;

        float remaining = GetSecondsRemaining();
        HostSetRoundState(CreateCurrentState(RoundPhase.Day, remaining, null, true));
    }

    private void CheckEarlyEliminationWin()
    {
        if (!NetworkInfo.IsHost || _roundState == null || _roundState.Phase != RoundPhase.Day)
            return;

        if (_dayStartedTeamCount < 2)
            return;

        float elapsed = DaySeconds - GetSecondsRemaining();
        if (elapsed < DayEarlyEndGraceSeconds)
            return;

        Team lastTeam = null;
        int livingTeams = 0;

        foreach (var team in _teamManager.Teams)
        {
            bool hasAlive = false;

            foreach (byte smallId in team.Players)
            {
                var player = PlayerIDManager.GetPlayerID(smallId);
                if (player != null && IsPlayerAlive(player))
                {
                    hasAlive = true;
                    break;
                }
            }

            if (hasAlive)
            {
                livingTeams++;
                lastTeam = team;
            }
        }

        if (livingTeams != 1 || lastTeam == null)
            return;

        // The round ends early only if the last living company is back in its own HQ.
        foreach (byte smallId in lastTeam.Players)
        {
            var player = PlayerIDManager.GetPlayerID(smallId);
            if (player == null || !IsPlayerAlive(player)) continue;

            if (!IsPlayerInOwnSpawnRoom(player, lastTeam))
                return;
        }

        EndRound(lastTeam);
    }

    // --- Config persistence ----------------------------------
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
