using UnityEngine;
using System.Collections.Generic;
using System.Linq;

namespace GenreFramework.Procedural
{
    /// <summary>
    /// 맵 경계에 벽 모듈을 배치하는 전략.
    /// MapGeneratorSettings 베이스만 사용 — 토폴로지 독립.
    /// 맵 경계 판정은 Settings.IsInsideMap()에 위임.
    /// </summary>
    public class PerimeterWallStrategy : IObstacleStrategy
    {
        public string Name => "PerimeterWall";

        public int Place(MapGenerationContext ctx)
        {
            var s = ctx.Settings;
            var cell = s.CellSize;
            int placed = 0;

            var wallModules = s.ModulePool?
                .Where(m => m.Category == s.WallCategory && m.Prefab != null)
                .ToList();

            if (wallModules == null || wallModules.Count == 0)
            {
                if (s.EnableDebugLog)
                    Debug.LogWarning($"[PerimeterWallStrategy] WallCategory({s.WallCategory}) 모듈이 없습니다");
                return 0;
            }

            // 맵 실제 크기 기반 그리드 범위 (Settings.GetMapWidth/Height로 통일)
            var gridMaxX = Mathf.CeilToInt(s.GetMapWidth() * 0.5f / cell);
            var gridMaxZ = Mathf.CeilToInt(s.GetMapHeight() * 0.5f / cell);

            for (int gx = -gridMaxX; gx <= gridMaxX; gx++)
            {
                for (int gz = -gridMaxZ; gz <= gridMaxZ; gz++)
                {
                    var offset = new Vector3(gx * cell, 0f, gz * cell);

                    // 이 셀이 맵 안에 있는지
                    if (!s.IsInsideMap(offset)) continue;

                    // 벽 두께만큼 안쪽 셀이 맵 밖이면 = 경계 셀
                    bool isEdge = false;
                    for (int t = 1; t <= s.WallThickness; t++)
                    {
                        // 4방향 중 하나라도 맵 밖이면 경계
                        var checkOffsets = new[]
                        {
                            new Vector3((gx + t) * cell, 0f, gz * cell),
                            new Vector3((gx - t) * cell, 0f, gz * cell),
                            new Vector3(gx * cell, 0f, (gz + t) * cell),
                            new Vector3(gx * cell, 0f, (gz - t) * cell),
                        };

                        foreach (var co in checkOffsets)
                        {
                            if (!s.IsInsideMap(co))
                            {
                                isEdge = true;
                                break;
                            }
                        }
                        if (isEdge) break;
                    }

                    if (!isEdge) continue;

                    // Lane 맵 전용: 경로 입구는 벽 배치 금지 (레인 통과 보장)
                    // Arena는 방사형 경로라 외벽과 교차 안 하므로 체크 불필요
                    if (ctx.Settings is LaneMapSettings && ctx.PathReservation != null
                        && ctx.PathReservation.IsPathCell(new Vector2Int(gx, gz)))
                        continue;

                    var pos = offset + ctx.Parent.position;
                    var module = ctx.SelectWeightedFromList(wallModules);
                    ctx.PlaceModuleSmart(module, pos, $"Wall_{gx}_{gz}");
                    placed++;
                }
            }

            if (s.EnableDebugLog)
                Debug.Log($"[PerimeterWallStrategy] {placed} wall modules placed");

            return placed;
        }
    }
}
