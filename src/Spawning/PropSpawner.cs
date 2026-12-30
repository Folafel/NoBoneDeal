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
    Round,   // project / round pickups: despawned when OnGamemodeStopped runs
    Store,   // purchased weapons: survive round resets
}

public static class PropSpawner
{
    private static readonly List<ushort> _roundEntityIds = new();
    private static int _roundGeneration;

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

        bool roundScoped = (lifetime == PropLifetime.Round);
        int generation = _roundGeneration;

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

                // Only round-scoped spawns care that the round ended mid-flight.
                // Store purchases ignore this and always survive.
                if (roundScoped && generation != _roundGeneration)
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

                if (roundScoped) _roundEntityIds.Add(info.Entity.ID);
                onSpawned?.Invoke(info.Entity.ID);
            },
        });
        return true;
    }

    //<summary>Round cleanup. Only touches props that were spawned with PropLifetime.Round.</summary>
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

    /// <summary>Call in OnLevelReady on host: old scene's props are gone, stale IDs must not linger.</summary>
    public static void ClearRoundTracking() => _roundEntityIds.Clear();
}