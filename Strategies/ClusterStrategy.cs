using UnityEngine;
using System.Collections.Generic;
using System.Linq;

namespace GenreFramework.Procedural
{
    /// <summary>
    /// 랜덤 위치에 모듈 군집을 배치하는 전략.
    /// MapGeneratorSettings 베이스만 사용 — 토폴로지 독립.
    /// </summary>
    public class ClusterStrategy : IObstacleStrategy
    {
        public string Name => "Cluster";

        public int Place(MapGenerationContext ctx)
        {
            var s = ctx.Settings;
            int totalPlaced = 0;

            var overlayModules = s.ModulePool?
                .Where(m => m.Category != MapModuleCategory.Ground && m.Category != MapModuleCategory.Wall && m.Prefab != null)
                .ToList();

            if (overlayModules == null || overlayModules.Count == 0) return 0;

            for (int c = 0; c < s.ClusterCount; c++)
            {
                // 군집 중심점: 맵 내 랜덤 (코어존 제외)
                Vector3 center = Vector3.zero;
                bool found = false;
                for (int tries = 0; tries < 20; tries++)
                {
                    center = ctx.RandomPointInMap();
                    if (!ctx.IsInCoreZone(center) && ctx.IsInsideMap(center) && !ctx.CheckOverlayCollision(new Bounds(center, Vector3.one * s.CellSize)))
                    {
                        found = true;
                        break;
                    }
                }
                if (!found) continue;

                for (int i = 0; i < s.ClusterSize; i++)
                {
                    var offset = new Vector3(
                        (float)(ctx.Rng.NextDouble() - 0.5) * s.ClusterSpread * s.CellSize * 2f,
                        0f,
                        (float)(ctx.Rng.NextDouble() - 0.5) * s.ClusterSpread * s.CellSize * 2f);
                    var pos = ctx.SnapToGrid(center + offset);

                    if (!ctx.IsInsideMap(pos)) continue;

                    var candidates = overlayModules
                        .Where(m => m.MaxCount == 0 || ctx.ModulePlacedCount.GetValueOrDefault(m) < m.MaxCount)
                        .ToList();
                    var module = ctx.SelectWeightedFromList(candidates);
                    if (module == null) break;

                    var halfSize = new Vector3(
                        module.GridSize.x * s.CellSize * 0.5f,
                        2f,
                        module.GridSize.y * s.CellSize * 0.5f);
                    var bounds = new Bounds(pos, halfSize * 2f);

                    if (!ctx.IsModuleInsideWalls(pos, module)) continue;
                    if (ctx.IsModuleOnPath(pos, module)) continue;
                    if (!ctx.IsModuleAllowedInZone(module, pos)) continue;
                    if (ctx.ViolatesMinSpacing(module, pos)) continue;

                    if (!ctx.CheckOverlayCollision(bounds))
                    {
                        ctx.PlaceModuleSmart(module, pos, $"Cluster_{c}_{i}");
                        totalPlaced++;
                    }
                }
            }

            if (s.EnableDebugLog)
                Debug.Log($"[ClusterStrategy] {totalPlaced} modules in {s.ClusterCount} clusters");

            return totalPlaced;
        }
    }
}
