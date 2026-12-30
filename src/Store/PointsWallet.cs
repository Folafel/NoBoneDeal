using System;

namespace NoBoneDeal.Store;

public static class PointsWallet
{
    public static int Points { get; private set; }

    public static event Action<int> OnPointsChanged;

    public static void Add(int amount)
    {
        if (amount <= 0) return;
        Points += amount;
        OnPointsChanged?.Invoke(Points);
    }

    public static bool CanAfford(int price) => Points >= price;

    public static bool TrySpend(int price)
    {
        if (price < 0 || Points < price) return false;
        Points -= price;
        OnPointsChanged?.Invoke(Points);
        return true;
    }

    // Call at round start/end; runs on every client since gamemode
    // started/stopped callbacks are driven by synced metadata.
    public static void Reset()
    {
        Points = 0;
        OnPointsChanged?.Invoke(Points);
    }
}