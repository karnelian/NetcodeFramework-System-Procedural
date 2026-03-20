using UnityEngine;
using System;
using System.Collections.Generic;
using System.Linq;

namespace GenreFramework.Procedural
{
    /// <summary>Obstacle 배치 전략 인터페이스</summary>
    public interface IObstacleStrategy
    {
        string Name { get; }
        int Place(MapGenerationContext context);
    }

    /// <summary>
    /// 전략에 전달되는 공유 컨텍스트.
    /// MapGeneratorSettings(베이스)만 참조 — 토폴로지 독립.
    /// </summary>
    public class MapGenerationContext
    {
        public MapGeneratorSettings Settings;
        public System.Random Rng;
        public Transform Parent;
        public List<PlacedModule> PlacedModules;
        public HashSet<Vector2Int> OccupiedCells;
        public Dictionary<MapModuleData, int> ModulePlacedCount;
        public IZoneProvider ZoneProvider;
        public PathReservation PathReservation;
        public SpatialGrid SpatialGrid;

        /// <summary>좌표가 맵 내부인지 판정 (Settings.IsInsideMap에 위임)</summary>
        public bool IsInsideMap(Vector3 worldPos)
        {
            var offset = worldPos - Parent.position;
            return Settings.IsInsideMap(offset);
        }

        /// <summary>모듈의 전체 크기가 벽 안쪽 영역에 들어오는지 확인 (Settings에 위임)</summary>
        public bool IsModuleInsideWalls(Vector3 worldPos, MapModuleData module)
        {
            var cell = Settings.CellSize;
            var halfX = module.GridSize.x * cell * 0.5f;
            var halfZ = module.GridSize.y * cell * 0.5f;
            var offset = worldPos - Parent.position;
            return Settings.IsInsideWalls(offset, halfX, halfZ);
        }

        /// <summary>코어존 내부인지 확인</summary>
        public bool IsInCoreZone(Vector3 worldPos)
        {
            var offset = worldPos - Parent.position;
            return new Vector2(offset.x, offset.z).magnitude <= Settings.GetCoreRadius();
        }

        /// <summary>오버레이 충돌 체크 (Ground 무시)</summary>
        public bool CheckOverlayCollision(Bounds bounds)
        {
            var expanded = bounds;
            expanded.Expand(Settings.ModuleMargin);

            var coreBounds = new Bounds(Parent.position, Vector3.one * Settings.GetCoreRadius() * 2f);
            if (expanded.Intersects(coreBounds)) return true;

            // SpatialGrid가 있으면 O(1) 근사 조회, 없으면 O(N) fallback
            if (SpatialGrid != null)
                return SpatialGrid.HasCollision(expanded, MapModuleCategory.Ground);

            foreach (var placed in PlacedModules)
            {
                if (placed.Data.Category == MapModuleCategory.Ground) continue;
                if (expanded.Intersects(placed.WorldBounds))
                    return true;
            }
            return false;
        }

        /// <summary>그리드 스냅</summary>
        public Vector3 SnapToGrid(Vector3 position)
        {
            var cell = Settings.CellSize;
            return new Vector3(
                Mathf.Round(position.x / cell) * cell,
                position.y,
                Mathf.Round(position.z / cell) * cell);
        }

        /// <summary>모듈 인스턴스화 + PlacedModules에 등록</summary>
        public GameObject PlaceModule(MapModuleData module, Vector3 position, Quaternion rotation, string name)
        {
            var instance = UnityEngine.Object.Instantiate(module.Prefab, position, rotation, Parent);
            instance.name = name;

            MapGeneratorHelper.SnapToGround(instance, position);

            var halfSize = new Vector3(
                module.GridSize.x * Settings.CellSize * 0.5f,
                2f,
                module.GridSize.y * Settings.CellSize * 0.5f);

            var placedModule = new PlacedModule
            {
                Instance = instance,
                Data = module,
                WorldBounds = new Bounds(position, halfSize * 2f),
                Zone = GetZone(position)
            };
            PlacedModules.Add(placedModule);
            SpatialGrid?.Insert(placedModule);

            ModulePlacedCount[module] = ModulePlacedCount.GetValueOrDefault(module) + 1;
            return instance;
        }

        /// <summary>가중치 랜덤 모듈 선택</summary>
        public MapModuleData SelectWeightedFromList(List<MapModuleData> candidates)
            => SelectWeightedStatic(candidates, Rng);

        /// <summary>Static 버전 — Context 없이도 사용 가능</summary>
        public static MapModuleData SelectWeightedStatic(List<MapModuleData> candidates, System.Random rng)
        {
            if (candidates == null || candidates.Count == 0) return null;
            var totalWeight = candidates.Sum(m => m.Weight);
            if (totalWeight <= 0f) return candidates[0];

            var roll = (float)(rng.NextDouble() * totalWeight);
            float cumulative = 0f;
            foreach (var c in candidates)
            {
                cumulative += c.Weight;
                if (roll <= cumulative) return c;
            }
            return candidates[^1];
        }

        /// <summary>맵 내 랜덤 포인트 (GetMapWidth/Height 기반 — 토폴로지 독립)</summary>
        public Vector3 RandomPointInMap()
        {
            var halfW = Settings.GetMapWidth() * 0.5f;
            var halfH = Settings.GetMapHeight() * 0.5f;
            var x = (float)(Rng.NextDouble() * 2.0 - 1.0) * halfW;
            var z = (float)(Rng.NextDouble() * 2.0 - 1.0) * halfH;
            return Parent.position + new Vector3(x, 0f, z);
        }

        // ===== Zone + Path 헬퍼 =====

        /// <summary>위치의 Zone 조회</summary>
        public MapZone GetZone(Vector3 worldPos) => ZoneProvider?.GetZone(worldPos, Parent.position) ?? MapZone.Middle;

        /// <summary>경로 셀인지 확인 (단일 포인트)</summary>
        public bool IsOnPath(Vector3 worldPos) => PathReservation?.IsOnPath(worldPos, Parent.position, Settings.CellSize) ?? false;

        /// <summary>모듈이 차지하는 모든 셀 중 하나라도 경로인지 확인</summary>
        public bool IsModuleOnPath(Vector3 worldPos, MapModuleData module)
        {
            if (PathReservation == null) return false;
            var cell = Settings.CellSize;
            var center = Parent.position;
            var gx = Mathf.RoundToInt((worldPos.x - center.x) / cell);
            var gz = Mathf.RoundToInt((worldPos.z - center.z) / cell);

            // 모듈 gridSize 범위의 모든 셀 체크
            var halfX = module.GridSize.x / 2;
            var halfZ = module.GridSize.y / 2;
            for (int dx = -halfX; dx <= halfX; dx++)
            {
                for (int dz = -halfZ; dz <= halfZ; dz++)
                {
                    if (PathReservation.IsPathCell(new Vector2Int(gx + dx, gz + dz)))
                        return true;
                }
            }
            return false;
        }

        /// <summary>가장 가까운 경로 방향</summary>
        public Vector3 GetNearestPathDir(Vector3 worldPos) => PathReservation?.GetNearestPathDirection(worldPos, Parent.position) ?? Vector3.forward;

        /// <summary>같은 종류 모듈이 최소 거리 이내에 있는지 확인</summary>
        public bool ViolatesMinSpacing(MapModuleData module, Vector3 worldPos)
        {
            if (module.MinSpacing <= 0) return false;
            var minDist = module.MinSpacing * Settings.CellSize;
            var minDistSq = minDist * minDist;

            // SpatialGrid 사용 시 주변만 검색
            if (SpatialGrid != null)
            {
                var searchBounds = new Bounds(worldPos, Vector3.one * minDist * 2f);
                var nearby = SpatialGrid.Query(searchBounds);
                foreach (var placed in nearby)
                {
                    if (placed.Data == module)
                    {
                        var distSq = (placed.WorldBounds.center - worldPos).sqrMagnitude;
                        if (distSq < minDistSq) return true;
                    }
                }
            }
            else
            {
                foreach (var placed in PlacedModules)
                {
                    if (placed.Data == module)
                    {
                        var distSq = (placed.WorldBounds.center - worldPos).sqrMagnitude;
                        if (distSq < minDistSq) return true;
                    }
                }
            }
            return false;
        }

        /// <summary>SmartRotation 적용 배치</summary>
        public GameObject PlaceModuleSmart(MapModuleData module, Vector3 position, string name)
        {
            var rotation = SmartRotation.Calculate(module, position, Parent.position, GetNearestPathDir(position), Rng);
            return PlaceModule(module, position, rotation, name);
        }

        /// <summary>모듈이 해당 Zone에서 허용되는지 확인</summary>
        public bool IsModuleAllowedInZone(MapModuleData module, Vector3 worldPos)
        {
            if (module.AllowedZones == null || module.AllowedZones.Length == 0)
            {
                // allowedZones 비어있으면 allowedRings에서 변환
                if (module.AllowedRings == null || module.AllowedRings.Length == 0) return true;
                var zone = GetZone(worldPos);
                foreach (var ring in module.AllowedRings)
                {
                    var mapped = ring switch
                    {
                        ArenaRing.Core => MapZone.Center,
                        ArenaRing.Inner => MapZone.Inner,
                        ArenaRing.Middle => MapZone.Middle,
                        ArenaRing.Outer => MapZone.Edge,
                        _ => MapZone.Middle
                    };
                    if (mapped == zone) return true;
                }
                return false;
            }

            var currentZone = GetZone(worldPos);
            return System.Array.IndexOf(module.AllowedZones, currentZone) >= 0;
        }
    }
}
