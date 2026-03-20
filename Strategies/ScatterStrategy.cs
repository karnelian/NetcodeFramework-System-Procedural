using UnityEngine;
using System;
using System.Collections.Generic;
using System.Linq;

namespace GenreFramework.Procedural
{
    /// <summary>
    /// 개별 랜덤 배치 전략.
    /// Arena: Ring 기반 밀도 배치.
    /// 다른 토폴로지: 맵 전체에 균등 배치 (density 파라미터 사용).
    /// </summary>
    public class ScatterStrategy : IObstacleStrategy
    {
        public string Name => "Scatter";

        public int Place(MapGenerationContext ctx)
        {
            // Arena: Ring 기반 배치
            if (ctx.Settings is ArenaMapSettings arenaSettings)
                return PlaceArenaScatter(ctx, arenaSettings);

            // 범용: 맵 전체 균등 배치
            return PlaceGenericScatter(ctx);
        }

        // ===== Arena 전용 (Ring 기반) =====

        private int PlaceArenaScatter(MapGenerationContext ctx, ArenaMapSettings arenaSettings)
        {
            int totalPlaced = 0;
            var wallMargin = ctx.Settings.WallThickness * ctx.Settings.CellSize;
            var safeOuterRadius = arenaSettings.OuterRadius - wallMargin;

            totalPlaced += PlaceInRing(ctx, ArenaRing.Inner, arenaSettings.CoreRadius, arenaSettings.InnerRadius, arenaSettings.InnerDensity);
            totalPlaced += PlaceInRing(ctx, ArenaRing.Middle, arenaSettings.InnerRadius, arenaSettings.MiddleRadius, arenaSettings.MiddleDensity);
            totalPlaced += PlaceInRing(ctx, ArenaRing.Outer, arenaSettings.MiddleRadius, safeOuterRadius, arenaSettings.OuterDensity);

            return totalPlaced;
        }

        private int PlaceInRing(MapGenerationContext ctx, ArenaRing ring, float innerR, float outerR, float density)
        {
            var overlayModules = GetOverlayModules(ctx, ring);
            if (overlayModules.Count == 0) return 0;

            var ringArea = Mathf.PI * (outerR * outerR - innerR * innerR);
            var avgModuleArea = ctx.Settings.CellSize * ctx.Settings.CellSize * 4f;
            var targetCount = Mathf.Max(1, Mathf.RoundToInt(ringArea * density / avgModuleArea));

            return PlaceModules(ctx, overlayModules, targetCount, () =>
            {
                var angle = (float)(ctx.Rng.NextDouble() * 2.0 * Math.PI);
                var radius = innerR + (float)(ctx.Rng.NextDouble() * (outerR - innerR));
                return ctx.Parent.position + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            }, $"Scatter_{ring}");
        }

        // ===== 범용 (맵 전체 균등) =====

        private int PlaceGenericScatter(MapGenerationContext ctx)
        {
            var overlayModules = GetOverlayModules(ctx);
            if (overlayModules.Count == 0) return 0;

            // 맵 면적 기반 목표 수 계산 (GetMapWidth/Height로 통일)
            var mapArea = ctx.Settings.GetMapWidth() * ctx.Settings.GetMapHeight();

            var density = 0.1f; // 기본 밀도
            var avgModuleArea = ctx.Settings.CellSize * ctx.Settings.CellSize * 4f;
            var targetCount = Mathf.Max(3, Mathf.RoundToInt(mapArea * density / avgModuleArea));

            return PlaceModules(ctx, overlayModules, targetCount, () => ctx.RandomPointInMap(), "Scatter_Generic");
        }

        // ===== 공통 배치 로직 =====

        private int PlaceModules(MapGenerationContext ctx, List<MapModuleData> overlayModules,
            int targetCount, Func<Vector3> positionGenerator, string namePrefix)
        {
            int placed = 0;
            int totalRetries = 0;
            var maxTotalRetries = targetCount * ctx.Settings.MaxRetries;

            while (placed < targetCount && totalRetries < maxTotalRetries)
            {
                var candidates = overlayModules
                    .Where(m => m.MaxCount == 0 || ctx.ModulePlacedCount.GetValueOrDefault(m) < m.MaxCount)
                    .ToList();
                var module = ctx.SelectWeightedFromList(candidates);
                if (module == null) break;

                var position = ctx.SnapToGrid(positionGenerator());

                if (!ctx.IsModuleInsideWalls(position, module)) { totalRetries++; continue; }
                if (ctx.IsModuleOnPath(position, module)) { totalRetries++; continue; }
                if (!ctx.IsModuleAllowedInZone(module, position)) { totalRetries++; continue; }
                if (ctx.ViolatesMinSpacing(module, position)) { totalRetries++; continue; }

                var halfSize = new Vector3(
                    module.GridSize.x * ctx.Settings.CellSize * 0.5f,
                    2f,
                    module.GridSize.y * ctx.Settings.CellSize * 0.5f);
                var bounds = new Bounds(position, halfSize * 2f);

                if (!ctx.CheckOverlayCollision(bounds))
                {
                    ctx.PlaceModuleSmart(module, position, $"{namePrefix}_{placed}");
                    placed++;
                }
                else
                {
                    totalRetries++;
                }
            }

            if (ctx.Settings.EnableDebugLog)
                Debug.Log($"[ScatterStrategy] {namePrefix}: {placed}/{targetCount} (retries: {totalRetries})");

            return placed;
        }

        // ===== Helpers =====

        private List<MapModuleData> GetOverlayModules(MapGenerationContext ctx, ArenaRing? ring = null)
        {
            var modules = ctx.Settings.ModulePool?
                .Where(m => m.Category != MapModuleCategory.Ground && m.Category != MapModuleCategory.Wall)
                .Where(m => m.Prefab != null);

            if (ring.HasValue)
                modules = modules?.Where(m => m.AllowedRings != null && m.AllowedRings.Contains(ring.Value));

            return modules?.ToList() ?? new List<MapModuleData>();
        }
    }
}
