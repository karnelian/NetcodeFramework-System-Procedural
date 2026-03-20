using UnityEngine;
using System.Collections.Generic;
using System.Linq;

namespace GenreFramework.Procedural
{
    /// <summary>
    /// 맵 생성기 공통 유틸리티. ArenaMapGenerator/LaneMapGenerator 등에서 공유.
    /// </summary>
    public static class MapGeneratorHelper
    {
        /// <summary>에디터/런타임 안전 삭제</summary>
        public static void SafeDestroy(Object obj)
        {
            if (obj == null) return;
#if UNITY_EDITOR
            if (!Application.isPlaying)
                Object.DestroyImmediate(obj);
            else
#endif
                Object.Destroy(obj);
        }

        /// <summary>프리팹 크기와 상관없이 cellSize에 정확히 맞추는 스케일링</summary>
        public static void FitToCellSize(GameObject instance, float cellSize)
        {
            var renderers = instance.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;

            var bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);

            var currentSize = bounds.size;
            var curScale = instance.transform.localScale;

            float scaleX = currentSize.x > 0.001f ? (cellSize / currentSize.x) * curScale.x : curScale.x;
            float scaleZ = currentSize.z > 0.001f ? (cellSize / currentSize.z) * curScale.z : curScale.z;

            instance.transform.localScale = new Vector3(scaleX, curScale.y, scaleZ);
        }
        /// <summary>런타임 모듈 배치 가능 여부 체크</summary>
        public static bool CanPlaceModule(Vector3 worldPos, MapModuleData module,
            MapGeneratorSettings settings, Transform parent, SpatialGrid spatialGrid,
            List<PlacedModule> placedModules)
        {
            var offset = worldPos - parent.position;
            if (!settings.IsInsideMap(offset)) return false;

            var cell = settings.CellSize;
            var halfX = module.GridSize.x * cell * 0.5f;
            var halfZ = module.GridSize.y * cell * 0.5f;
            if (!settings.IsInsideWalls(offset, halfX, halfZ)) return false;

            var bounds = new Bounds(worldPos, new Vector3(halfX * 2f, 4f, halfZ * 2f));
            bounds.Expand(settings.ModuleMargin);

            if (spatialGrid != null)
                return !spatialGrid.HasCollision(bounds, MapModuleCategory.Ground);

            foreach (var placed in placedModules)
            {
                if (placed.Data.Category == MapModuleCategory.Ground) continue;
                if (bounds.Intersects(placed.WorldBounds)) return false;
            }
            return true;
        }

        /// <summary>런타임 모듈 배치</summary>
        public static PlacedModule? PlaceModuleAt(Vector3 worldPos, MapModuleData module,
            MapGeneratorSettings settings, Transform parent, SpatialGrid spatialGrid,
            List<PlacedModule> placedModules, Dictionary<MapModuleData, int> modulePlacedCount,
            IZoneProvider zoneProvider)
        {
            if (!CanPlaceModule(worldPos, module, settings, parent, spatialGrid, placedModules))
                return null;

            var cell = settings.CellSize;
            var rotation = SmartRotation.Calculate(module, worldPos, parent.position, Vector3.forward, new System.Random());
            var instance = Object.Instantiate(module.Prefab, worldPos, rotation, parent);
            instance.name = $"Runtime_{module.name}_{placedModules.Count}";

            SnapToGround(instance, worldPos);

            var halfSize = new Vector3(module.GridSize.x * cell * 0.5f, 2f, module.GridSize.y * cell * 0.5f);
            var placed = new PlacedModule
            {
                Instance = instance,
                Data = module,
                WorldBounds = new Bounds(worldPos, halfSize * 2f),
                Zone = zoneProvider?.GetZone(worldPos, parent.position) ?? MapZone.Middle
            };

            placedModules.Add(placed);
            spatialGrid?.Insert(placed);
            modulePlacedCount[module] = modulePlacedCount.GetValueOrDefault(module) + 1;

            return placed;
        }

        /// <summary>런타임 모듈 제거</summary>
        public static bool RemoveModuleAt(Vector3 worldPos, float cellSize,
            List<PlacedModule> placedModules, SpatialGrid spatialGrid)
        {
            for (int i = placedModules.Count - 1; i >= 0; i--)
            {
                var m = placedModules[i];
                if (m.Data.Category == MapModuleCategory.Ground || m.Data.Category == MapModuleCategory.Wall)
                    continue;

                if (m.WorldBounds.Contains(worldPos))
                {
                    spatialGrid?.Remove(m);
                    SafeDestroy(m.Instance);
                    placedModules.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }

        /// <summary>활성화된 전략 리스트 생성</summary>
        public static List<IObstacleStrategy> GetActiveStrategies(ObstaclePlacementStrategy flags)
        {
            var strategies = new List<IObstacleStrategy>();
            if (flags.HasFlag(ObstaclePlacementStrategy.PerimeterWall))
                strategies.Add(new PerimeterWallStrategy());
            if (flags.HasFlag(ObstaclePlacementStrategy.Cluster))
                strategies.Add(new ClusterStrategy());
            if (flags.HasFlag(ObstaclePlacementStrategy.Scatter))
                strategies.Add(new ScatterStrategy());
            return strategies;
        }

        /// <summary>모듈을 Ground 표면 위에 올려놓기 (Y 오프셋)</summary>
        public static void SnapToGround(GameObject instance, Vector3 basePosition)
        {
            var renderers = instance.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;

            var b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                b.Encapsulate(renderers[i].bounds);

            float yOffset = basePosition.y - b.min.y + 0.01f;
            instance.transform.position += new Vector3(0f, yOffset, 0f);
        }

        /// <summary>Ground 모듈 필터링</summary>
        public static List<MapModuleData> GetGroundModules(MapGeneratorSettings settings)
        {
            return settings.ModulePool?
                .Where(m => m.Category == MapModuleCategory.Ground && m.Prefab != null)
                .ToList() ?? new List<MapModuleData>();
        }

        /// <summary>NavMesh 런타임 Bake</summary>
        public static void BakeNavMesh(Transform parent, bool useRuntimeBake)
        {
            if (!useRuntimeBake) return;
            var surface = parent.GetComponent<Unity.AI.Navigation.NavMeshSurface>();
            if (surface == null)
                surface = parent.gameObject.AddComponent<Unity.AI.Navigation.NavMeshSurface>();
            surface.collectObjects = Unity.AI.Navigation.CollectObjects.Children;
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
        }
    }
}
