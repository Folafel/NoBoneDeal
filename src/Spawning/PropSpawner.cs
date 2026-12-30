using System;
using System.Collections.Generic;
using LabFusion.Entities;
using LabFusion.Marrow.Pool;
using LabFusion.Network;
using LabFusion.RPC;
using UnityEngine;

namespace NoBoneDeal.Spawning;

public enum PropLifetime
{
    Round,   // project / round pickups: despawned at the end of each day
    Store,   // purchased gear: lasts for the current day, then is despawned
}

public static class PropSpawner
{
    private static readonly List<ushort> _roundEntityIds = new();
    private static readonly List<ushort> _storeEntityIds = new();
    private static int _roundGeneration;
    private static int _storeGeneration;

    public static bool Spawn(string barcode, Vector3 position, Quaternion rotation,
    PropLifetime lifetime = PropLifetime.Round, Action<ushort> onSpawned = null)
    {
        if (string.IsNullOrEmpty(barcode)) return false;
        if (rotation.x == 0f && rotation.y == 0f && rotation.z == 0f && rotation.w == 0f)
        {
            rotation = Quaternion.identity;
        }

        var spawnable = LocalAssetSpawner.CreateSpawnable(barcode);
        LocalAssetSpawner.Register(spawnable);

        bool roundScoped = lifetime == PropLifetime.Round;
        bool storeScoped = lifetime == PropLifetime.Store;
        int roundGeneration = _roundGeneration;
        int storeGeneration = _storeGeneration;

        NetworkAssetSpawner.Spawn(new NetworkAssetSpawner.SpawnRequestInfo()
        {
            Spawnable = spawnable,
            Position = position,
            Rotation = rotation,
            SpawnEffect = true,
            SpawnSource = EntitySource.Player,
            SpawnCallback = info =>
            {
                if (info.Entity == null) return;

                // If the day ended while the spawn was in flight, clean it up.
                bool staleRound = roundScoped && roundGeneration != _roundGeneration;
                bool staleStore = storeScoped && storeGeneration != _storeGeneration;

                if (staleRound || staleStore)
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

                if (roundScoped)
                    _roundEntityIds.Add(info.Entity.ID);
                else if (storeScoped)
                    _storeEntityIds.Add(info.Entity.ID);

                onSpawned?.Invoke(info.Entity.ID);
            },
        });
        return true;
    }

    /// <summary>Round cleanup. Only touches props spawned with PropLifetime.Round.</summary>
    public static void DespawnRoundProps()
    {
        _roundGeneration++; // invalidate in-flight round spawns

        if (NetworkInfo.HasServer)
        {
            foreach (var id in _roundEntityIds)
            {
                NetworkAssetSpawner.Despawn(new NetworkAssetSpawner.DespawnRequestInfo()
                {
                    EntityID = id,
                    DespawnEffect = false,
                });
            }
        }

        _roundEntityIds.Clear();
    }

    /// <summary>End-of-day cleanup for gear bought during Negotiation.</summary>
    public static void DespawnStoreProps()
    {
        _storeGeneration++; // invalidate in-flight purchases

        if (NetworkInfo.HasServer)
        {
            foreach (var id in _storeEntityIds)
            {
                NetworkAssetSpawner.Despawn(new NetworkAssetSpawner.DespawnRequestInfo()
                {
                    EntityID = id,
                    DespawnEffect = false,
                });
            }
        }

        _storeEntityIds.Clear();
    }

    /// <summary>Call in OnLevelReady on host: old scene's props are gone, stale IDs must not linger.</summary>
    public static void ClearRoundTracking()
    {
        _roundGeneration++;
        _storeGeneration++;
        _roundEntityIds.Clear();
        _storeEntityIds.Clear();
    }
}
