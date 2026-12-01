using System.Reflection;
using HarmonyLib;
using KydlCore.Common;
using MoveIt.Features.Moves.Domain;
using UnityEngine;

namespace MoveIt.Features.Moves.Infrastructure
{
    /// <summary>
    /// Game side of <see cref="SupportRules"/>: after a loaded piece was moved, makes WearNTear recalculate its support and the support of every piece
    /// that touched it before or touches it now. Runs on every peer; each peer clears the caches of the copies it owns, so no extra message is needed
    /// (only the owner of a piece runs its support update).
    /// </summary>
    internal static class SupportRefresh
    {
        static readonly MethodInfo ClearCache = AccessTools.Method(typeof(WearNTear), "ClearCachedSupport");
        static readonly MethodInfo SetupColliders = AccessTools.Method(typeof(WearNTear), "SetupColliders");
        static readonly Collider[] Hits = new Collider[256];

        /// <summary>
        /// Call AFTER the piece's transform moved. <paramref name="oldPosition"/> is where it stood before. Expected outcome: the number of pieces
        /// whose support cache was dropped (0 when the piece has no WearNTear and nothing touches it).
        /// </summary>
        internal static int Refresh(GameObject moved, Vector3 oldPosition)
        {
            int cleared = 0;
            if (ClearCache == null || SetupColliders == null)
            {
                ModLog.Warn($"SupportRefresh.Refresh({moved.name}): ClearCachedSupport found={ClearCache != null}, SetupColliders found={SetupColliders != null} (game changed?) - support is NOT recalculated");
                return 0;
            }
            WearNTear own = moved.GetComponent<WearNTear>();
            float extent = own == null ? 0f : MaxExtent(own);
            float radius = SupportRules.ScanRadius(extent);
            Physics.SyncTransforms();
            if (own != null)
            {
                SetupColliders.Invoke(own, null);       // its cached bounds still describe the old spot
                ClearCache.Invoke(own, null);
                own.OnPlaced();                         // next update also clears the neighbours at the new spot
                cleared++;
            }
            cleared += ClearAround(oldPosition, radius, own) + ClearAround(moved.transform.position, radius, own);
            ModLog.Verbose($"SupportRefresh.Refresh({moved.name}): radius={radius}, caches cleared={cleared}");
            return cleared;
        }

        static float MaxExtent(WearNTear piece)
        {
            float extent = 0f;
            foreach (Collider c in piece.GetComponentsInChildren<Collider>(true)) extent = Mathf.Max(extent, c.bounds.extents.magnitude);
            ModLog.Verbose($"SupportRefresh.MaxExtent({piece.name}): {extent}");
            return extent;
        }

        static int ClearAround(Vector3 centre, float radius, WearNTear skip)
        {
            int count = Physics.OverlapSphereNonAlloc(centre, radius, Hits);
            int cleared = 0;
            for (int i = 0; i < count; i++)
            {
                WearNTear neighbour = Hits[i].GetComponentInParent<WearNTear>();
                if (neighbour == null || neighbour == skip) continue;
                ClearCache.Invoke(neighbour, null);
                cleared++;
            }
            ModLog.Verbose($"SupportRefresh.ClearAround(centre={centre}, radius={radius}): {cleared} cleared of {count} hit(s)");
            return cleared;
        }
    }
}
