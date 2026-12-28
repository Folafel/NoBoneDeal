using LabFusion.Entities;
using LabFusion.Menu.Data;
using LabFusion.Network;
using LabFusion.Player;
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

    public override string Author => "YourName";

    public override string Description =>
        "A starter gamemode template. " +
        "Players earn bits over time while the gamemode is running. " +
        "Use this as a base for your own Fusion gamemode.";

    /// <summary>
    /// A simple square logo shown in the gamemode menu. Return null for none.
    /// </summary>
    public override Texture Logo => null;

    // --- Gamemode behaviour flags -------------------------------------------

    public override bool DisableDevTools => false;
    public override bool DisableSpawnGun => false;
    public override bool DisableManualUnragdoll => false;

    // --- Settings ------------------------------------------------------------

    /// <summary>
    /// Bits awarded to each player every second while the gamemode is active.
    /// </summary>
    public int BitsPerSecond { get; set; } = 5;

    /// <summary>
    /// Builds the settings panel shown in the Fusion menu for this gamemode.
    /// </summary>
    public override GroupElementData CreateSettingsGroup()
    {
        var group = base.CreateSettingsGroup();

        var settings = new GroupElementData("Settings");

        var bitsPerSecond = new IntElementData()
        {
            Title = "Bits Per Second",
            Value = BitsPerSecond,
            Increment = 1,
            MinValue = 0,
            MaxValue = 100,
            OnValueChanged = (v) => BitsPerSecond = v,
        };

        settings.AddElement(bitsPerSecond);
        group.AddElement(settings);

        return group;
    }

    // --- Gamemode lifecycle --------------------------------------------------

    public override void OnGamemodeRegistered()
    {
        // Hook into Fusion events here (e.g. nametags, triggers).
    }

    public override void OnGamemodeUnregistered()
    {
        // Unhook any events registered in OnGamemodeRegistered.
    }

    public override void OnGamemodeSelected()
    {
        // Called when this gamemode is selected for the server (host only).
    }

    public override void OnGamemodeDeselected()
    {
        // Called when this gamemode is deselected.
    }

    public override void OnGamemodeStarted()
    {
        base.OnGamemodeStarted();

        if (NetworkInfo.IsHost)
        {
            Notifier.Send(new Notification()
            {
                ShowPopup = true,
                Title = "No Bone Deal",
                Message = "Gamemode started! Earning bits over time...",
                PopupLength = 3f,
                Type = NotificationType.INFORMATION,
            });
        }
    }

    public override void OnGamemodeStopped()
    {
        base.OnGamemodeStopped();
    }

    public override void OnGamemodeReady()
    {
        // Called when the gamemode is ready to start.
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

    /// <summary>
    /// Returns whether the gamemode can be started.
    /// </summary>
    public override bool CheckReadyConditions()
    {
        // Require at least 1 player (the host).
        return PlayerIDManager.PlayerIDs.Count >= 1;
    }

    // --- Updates -------------------------------------------------------------

    private float _bitsTimer = 0f;

    protected override void OnUpdate()
    {
        if (!IsStarted)
        {
            return;
        }

        // Award bits to the local player every second.
        _bitsTimer += TimeReferences.DeltaTime;
        while (_bitsTimer >= 1f)
        {
            _bitsTimer -= 1f;

            if (BitsPerSecond > 0 && NetworkInfo.IsHost)
            {
                PointItemManager.RewardBits(BitsPerSecond);
            }
        }
    }

    protected override void OnFixedUpdate() { }

    protected override void OnLateUpdate() { }
}
