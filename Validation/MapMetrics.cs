using UnityEngine;
using System.Collections.Generic;
using System.Linq;

namespace GenreFramework.Procedural
{
    /// <summary>
    /// 생성된 맵의 품질을 분석하여 수치화한다.
    /// 밀도 균형, 접근성, 모듈 분포 등을 검증.
    /// </summary>
    public struct MapMetricsResult
    {
        /// <summary>전체 Ground 타일 수</summary>
        public int GroundTileCount;
        /// <summary>전체 Overlay 모듈 수</summary>
        public int OverlayCount;
        /// <summary>카테고리별 모듈 수</summary>
        public Dictionary<MapModuleCategory, int> CategoryCounts;
        /// <summary>밀도 (Overlay / Ground 비율)</summary>
        public float DensityRatio;
        /// <summary>빈 영역 비율 (Overlay가 없는 Ground 비율)</summary>
        public float EmptyRatio;
        /// <summary>경로 접근성 (PathValidator 결과)</summary>
        public bool PathAccessible;
        /// <summary>종합 품질 점수 (0~100)</summary>
        public int QualityScore;

        public override string ToString() =>
            $"Quality={QualityScore}/100, Ground={GroundTileCount}, Overlay={OverlayCount}, " +
            $"Density={DensityRatio:P1}, Empty={EmptyRatio:P1}, PathOK={PathAccessible}";
    }

    public static class MapMetrics
    {
        /// <summary>맵 품질을 분석한다</summary>
        public static MapMetricsResult Analyze(List<PlacedModule> placedModules,
            MapGeneratorSettings settings, Transform parent)
        {
            var result = new MapMetricsResult
            {
                CategoryCounts = new Dictionary<MapModuleCategory, int>()
            };

            // 카테고리별 카운트
            foreach (var module in placedModules)
            {
                var cat = module.Data.Category;
                result.CategoryCounts[cat] = result.CategoryCounts.GetValueOrDefault(cat) + 1;

                if (cat == MapModuleCategory.Ground)
                    result.GroundTileCount++;
                else if (cat != MapModuleCategory.Wall) // 벽은 구조물이므로 Overlay에서 제외
                    result.OverlayCount++;
            }

            // 밀도 비율
            result.DensityRatio = result.GroundTileCount > 0
                ? (float)result.OverlayCount / result.GroundTileCount
                : 0f;

            // 빈 영역 분석 (SpatialGrid 없이 간단 계산)
            var overlayBounds = placedModules
                .Where(m => m.Data.Category != MapModuleCategory.Ground && m.Data.Category != MapModuleCategory.Wall)
                .Select(m => m.WorldBounds)
                .ToList();

            // 맵 크기 기반 스캔 범위 (GetMapWidth/Height로 통일)
            var cellSize = settings.CellSize;
            var gridSizeX = Mathf.CeilToInt(settings.GetMapWidth() / cellSize);
            var gridSizeZ = Mathf.CeilToInt(settings.GetMapHeight() / cellSize);
            int totalCells = 0;
            int emptyCells = 0;

            for (int x = -gridSizeX / 2; x <= gridSizeX / 2; x++)
            {
                for (int z = -gridSizeZ / 2; z <= gridSizeZ / 2; z++)
                {
                    var pos = new Vector3(x * cellSize, 0f, z * cellSize);
                    if (!settings.IsInsideMap(pos)) continue;

                    totalCells++;
                    bool hasOverlay = overlayBounds.Any(b => b.Contains(pos + parent.position));
                    if (!hasOverlay) emptyCells++;
                }
            }
            result.EmptyRatio = totalCells > 0 ? (float)emptyCells / totalCells : 1f;

            // 경로 접근성
            result.PathAccessible = PathValidator.Validate(settings, parent);

            // 종합 점수 계산
            result.QualityScore = CalculateScore(result);

            return result;
        }

        private static int CalculateScore(MapMetricsResult result)
        {
            int score = 0;

            // 경로 접근성 (40점)
            if (result.PathAccessible) score += 40;

            // 밀도 적절성 (30점) — 0.005~0.5 범위가 이상적
            if (result.DensityRatio >= 0.005f && result.DensityRatio <= 0.5f)
                score += 30;
            else if (result.DensityRatio > 0f && result.DensityRatio <= 0.4f)
                score += 15;

            // 빈 영역 적절성 (20점) — Grid Board는 20%~80%, 나머지는 60~99%
            if (result.EmptyRatio >= 0.2f && result.EmptyRatio <= 0.99f)
                score += 20;
            else if (result.EmptyRatio >= 0.4f)
                score += 10;

            // 카테고리 다양성 (10점) — 3종 이상
            var nonGroundCategories = result.CategoryCounts
                .Where(kv => kv.Key != MapModuleCategory.Ground && kv.Key != MapModuleCategory.Wall)
                .Count(kv => kv.Value > 0);
            if (nonGroundCategories >= 2) score += 10;
            else if (nonGroundCategories >= 1) score += 5;

            return score;
        }
    }
}
