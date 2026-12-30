using BoneLib.BoneMenu;
using NoBoneDeal.Spawning; 
using UnityEngine;
using BoneLib; // Player
using MelonLoader;

namespace NoBoneDeal.Store;

public static class StoreMenu
{
    private static bool _built;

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

        Page root = Page.Root.CreatePage("No Bone Deal", Color.yellow);
        Page store = root.CreatePage("Store", Color.white);

        foreach (var item in StoreCatalog.Items)
        {
            var captured = item;
            store.CreateFunction($"{captured.DisplayName} ({captured.Price} pts)", Color.white, () => Buy(captured));
        }
    }

    private static void Buy(StoreItem item)
    {
        if (!PointsWallet.CanAfford(item.Price))
            return;

        var head = Player.Head;
        var position = head.position + head.forward * 0.5f;

        PropSpawner.Spawn(item.Barcode, position, Quaternion.identity,
            PropLifetime.Store, _ => MelonLogger.Msg($"Bought {item.DisplayName}", 1)); // callback fires on requester on success
    }
}