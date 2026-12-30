using BoneLib.BoneMenu;
using NoBoneDeal.Gamemodes;
using NoBoneDeal.Spawning;
using UnityEngine;
using BoneLib; // Player
using MelonLoader;

namespace NoBoneDeal.Store;

public static class StoreMenu
{
    private static bool _built;
    private static StringElement _balanceElement;

    public static void Initialize()
    {
        if (Page.Root != null)
            Build();
        else
            Hooking.OnUIRigCreated += OnUIRigCreated;
    }

    private static void OnUIRigCreated()
    {
        Hooking.OnUIRigCreated -= OnUIRigCreated;
        Build();
    }

    private static void Build()
    {
        if (_built || Page.Root == null) return;
        _built = true;

        Page root = Page.Root.CreatePage("No Bone Deal", Color.white);
        Page store = root.CreatePage("Store", Color.white);
        Page team = root.CreatePage("Team", Color.white);

        _balanceElement = store.CreateString("Balance", Color.white, $"{PointsWallet.Points} pts", null);
        PointsWallet.OnPointsChanged += OnPointsChanged;

        foreach (var item in StoreCatalog.Items)
        {
            store.CreateFunction($"{item.DisplayName} ({item.Price} pts)", Color.white, () => Buy(item));
        }

        team.CreateString("Company", Color.white, "Pick during Intermission", null);
        team.CreateFunction("Join Renetti", Color.white, () => NoBoneDealGamemode.Instance?.RequestTeamChange("Renetti"));
        team.CreateFunction("Join Halfwel", Color.white, () => NoBoneDealGamemode.Instance?.RequestTeamChange("Halfwel"));
        team.CreateFunction("Join Bergmann", Color.white, () => NoBoneDealGamemode.Instance?.RequestTeamChange("Bergmann"));
        team.CreateFunction("Spectate", Color.white, () => NoBoneDealGamemode.Instance?.RequestTeamChange(NoBoneDealGamemode.SpectateRequest));
    }

    private static void OnPointsChanged(int points)
    {
        if (_balanceElement != null)
            _balanceElement.Value = $"{points} pts";
    }

    private static void Buy(StoreItem item)
    {
        if (NoBoneDealGamemode.Instance != null && !NoBoneDealGamemode.Instance.CanPurchaseNow)
        {
            MelonLogger.Msg("Gear can only be purchased during Negotiation.", 1);
            return;
        }

        var head = Player.Head;
        if (head == null)
        {
            MelonLogger.Msg("Cannot buy gear: player head not found.", 1);
            return;
        }

        if (!PointsWallet.TrySpend(item.Price))
            return;

        var position = head.position + head.forward * 0.5f;

        bool spawned = PropSpawner.Spawn(item.Barcode, position, Quaternion.identity,
            PropLifetime.Store, _ => MelonLogger.Msg($"Bought {item.DisplayName}", 1));

        if (!spawned)
            PointsWallet.Add(item.Price); // refund if the spawn request was rejected immediately
    }
}
