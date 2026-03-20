using UnityEngine;
using System;
using System.Collections.Generic;
using System.Linq;
using NetcodeFramework.EventSystem;

namespace GenreFramework.Procedural
{
    /// <summary>
    /// Lane 토폴로지 맵 생성기.
    /// 시작→끝 방향성 경로 N개 + Ground + Obstacle.
    /// 기존 전략(PerimeterWall/Scatter/Cluster) 재사용.
    /// </summary>
    public class LaneMapGenerator : IMapGenerator
    {
        private readonly LaneMapSettings _settings;
        private readonly Transform _parent;

        private System.Random _rng;
        private int _currentSeed;
        private bool _isGenerated;

        private readonly List<PlacedModule> _placedModules = new();
        private int _groundTileCount;

        private readonly HashSet<Vector2Int> _occupiedCells = new();
        private readonly Dictionary<MapModuleData, int> _modulePlacedCount = new();
        private SpatialGrid _spatialGrid;
        private IZoneProvider _zoneProvider;
        private PathReservation _pathReservation;

        private List<List<Vector3>> _lanes;

        public bool IsGenerated => _isGenerated;
        public int CurrentSeed => _currentSeed;
        public IReadOnlyList<PlacedModule> GetPlacedModules() => _placedModules.AsReadOnly();
        public int GroundTileCount => _groundTileCount;
        public MapGeneratorSettings GetSettings() => _settings;
        public float CellSize => _settings.CellSize;

        public bool CanPlaceModule(Vector3 worldPosition, MapModuleData module)
            => MapGeneratorHelper.CanPlaceModule(worldPosition, module, _settings, _parent, _spatialGrid, _placedModules);

        public PlacedModule? PlaceModuleAt(Vector3 worldPosition, MapModuleData module)
            => MapGeneratorHelper.PlaceModuleAt(worldPosition, module, _settings, _parent, _spatialGrid, _placedModules, _modulePlacedCount, null);

        public bool RemoveModuleAt(Vector3 worldPosition)
            => MapGeneratorHelper.RemoveModuleAt(worldPosition, _settings.CellSize, _placedModules, _spatialGrid);
        internal List<List<Vector3>> LanesForEditor => _lanes;

        public LaneMapGenerator(LaneMapSettings settings, Transform parent)
        {
            _settings = settings;
            _parent = parent;
        }

        public void Generate(int seed)
        {
            Clear();
            _currentSeed = seed;
            _rng = new System.Random(seed);

            // Step 1: 경로 생성
            _lanes = LanePathGenerator.GenerateLanes(_settings, _parent.position, _rng);
            var laneCells = LanePathGenerator.GetLaneCells(_lanes, _parent.position,
                _settings.CellSize, _settings.LaneWidth);

            // Step 2: Zone + SpatialGrid
            _zoneProvider = new LaneZoneProvider(_lanes, _settings.LaneWidth,
                _settings.MapLength, _settings.MapWidth);
            _spatialGrid = new SpatialGrid(_settings.CellSize * 4f);

            // Step 3: PathReservation (경로 셀을 예약)
            _pathReservation = new PathReservation();
            _pathReservation.AddPathCells(laneCells);

            // Step 4: Ground 타일 (사각형 맵 전체)
            PlaceGroundTiles();

            // Step 5: Obstacle 배치 (기존 전략 재사용)
            var context = CreateContext();
            foreach (var strategy in GetActiveStrategies())
            {
                int placed = strategy.Place(context);
                if (_settings.EnableDebugLog)
                    Debug.Log($"[LaneMapGenerator] Strategy {strategy.Name}: {placed} modules placed");
            }

            // Step 6: NavMesh Bake
            BakeNavMesh();

            // Step 7: 경로 검증
            if (_settings.EnablePathValidation)
                ValidateLanePaths();

            // Step 8: 이벤트
            _isGenerated = true;
            PublishMapGenerated();

            if (_settings.EnableDebugLog)
            {
                Debug.Log($"[LaneMapGenerator] Generated: seed={seed}, lanes={_lanes.Count}, groundTiles={_groundTileCount}, overlayModules={_placedModules.Count - _groundTileCount}");
                var metrics = MapMetrics.Analyze(_placedModules, _settings, _parent);
                Debug.Log($"[LaneMapGenerator] Metrics: {metrics}");
            }
        }

        public void Clear()
        {
            foreach (var placed in _placedModules)
            {
                if (placed.Instance != null)
                    MapGeneratorHelper.SafeDestroy(placed.Instance);
            }
            _placedModules.Clear();
            _occupiedCells.Clear();
            _modulePlacedCount.Clear();
            _spatialGrid?.Clear();
            _groundTileCount = 0;
            _lanes = null;

            for (int i = _parent.childCount - 1; i >= 0; i--)
                MapGeneratorHelper.SafeDestroy(_parent.GetChild(i).gameObject);

            _isGenerated = false;

            if (EventBus.HasInstance)
                EventBus.instance.Publish(new OnMapCleared());
        }

        public bool IsInsideBounds(Vector3 worldPosition)
        {
            var offset = worldPosition - _parent.position;
            return _settings.IsInsideMap(offset);
        }

        public MapZone GetZoneAt(Vector3 worldPosition)
            => _zoneProvider?.GetZone(worldPosition, _parent.position) ?? MapZone.Middle;

        public bool IsPlaceableAt(Vector3 worldPosition)
        {
            if (!IsInsideBounds(worldPosition)) return false;
            foreach (var placed in _placedModules)
            {
                if (placed.WorldBounds.Contains(worldPosition))
                    return placed.Data.IsPlaceable;
            }
            return false;
        }

        // ===== Ground =====

        private void PlaceGroundTiles()
        {
            var groundModules = _settings.ModulePool?
                .Where(m => m.Category == MapModuleCategory.Ground && m.Prefab != null)
                .ToList();
            if (groundModules == null || groundModules.Count == 0) return;

            var cell = _settings.CellSize;
            var center = _parent.position;
            var halfL = Mathf.CeilToInt(_settings.MapLength * 0.5f / cell);
            var halfW = Mathf.CeilToInt(_settings.MapWidth * 0.5f / cell);

            for (int gx = -halfL; gx <= halfL; gx++)
            {
                for (int gz = -halfW; gz <= halfW; gz++)
                {
                    var worldPos = new Vector3(gx * cell, 0f, gz * cell) + center;
                    _occupiedCells.Add(new Vector2Int(gx, gz));

                    // Zone에 맞는 Ground 모듈 선택 (경로 위 vs 외곽)
                    var zone = _zoneProvider.GetZone(worldPos, center);
                    var ring = ZoneToRing(zone);
                    var filtered = groundModules
                        .Where(m => m.AllowedRings == null || m.AllowedRings.Length == 0 || m.AllowedRings.Contains(ring))
                        .ToList();
                    var module = MapGenerationContext.SelectWeightedStatic(
                        filtered.Count > 0 ? filtered : groundModules, _rng);

                    var instance = UnityEngine.Object.Instantiate(module.Prefab, worldPos, Quaternion.identity, _parent);
                    instance.name = $"Ground_{gx}_{gz}";
                    instance.isStatic = true;
                    MapGeneratorHelper.FitToCellSize(instance, cell);

                    _placedModules.Add(new PlacedModule
                    {
                        Instance = instance,
                        Data = module,
                        WorldBounds = new Bounds(worldPos, new Vector3(cell, 0.2f, cell)),
                        Zone = zone
                    });
                    _groundTileCount++;
                }
            }

            if (_settings.EnableDebugLog)
                Debug.Log($"[LaneMapGenerator] Ground tiles: {_groundTileCount}");
        }

        private static ArenaRing ZoneToRing(MapZone zone) => zone switch
        {
            MapZone.Center => ArenaRing.Core,
            MapZone.Inner => ArenaRing.Inner,
            MapZone.Middle => ArenaRing.Middle,
            MapZone.Edge => ArenaRing.Outer,
            MapZone.Corner => ArenaRing.Outer,
            _ => ArenaRing.Middle
        };

        // ===== Strategy =====

        private MapGenerationContext CreateContext() => new()
        {
            Settings = _settings,
            Rng = _rng,
            Parent = _parent,
            PlacedModules = _placedModules,
            OccupiedCells = _occupiedCells,
            ModulePlacedCount = _modulePlacedCount,
            ZoneProvider = _zoneProvider,
            PathReservation = _pathReservation,
            SpatialGrid = _spatialGrid
        };

        private List<IObstacleStrategy> GetActiveStrategies()
        {
            var strategies = new List<IObstacleStrategy>();
            var flags = _settings.ActiveStrategies;

            if (flags.HasFlag(ObstaclePlacementStrategy.PerimeterWall))
                strategies.Add(new PerimeterWallStrategy());
            if (flags.HasFlag(ObstaclePlacementStrategy.Cluster))
                strategies.Add(new ClusterStrategy());
            if (flags.HasFlag(ObstaclePlacementStrategy.Scatter))
                strategies.Add(new ScatterStrategy());

            return strategies;
        }

        // ===== Validation =====

        private void ValidateLanePaths()
        {
            // 각 레인의 시작→끝 NavMesh 경로 검증
            if (_lanes == null) return;

            int passCount = 0;
            foreach (var lane in _lanes)
            {
                if (lane.Count < 2) continue;
                var start = lane[0] + Vector3.up * 0.5f;
                var end = lane[^1] + Vector3.up * 0.5f;

                var path = new UnityEngine.AI.NavMeshPath();
                if (UnityEngine.AI.NavMesh.SamplePosition(start, out var startHit, 5f, UnityEngine.AI.NavMesh.AllAreas) &&
                    UnityEngine.AI.NavMesh.SamplePosition(end, out var endHit, 5f, UnityEngine.AI.NavMesh.AllAreas))
                {
                    if (UnityEngine.AI.NavMesh.CalculatePath(startHit.position, endHit.position, UnityEngine.AI.NavMesh.AllAreas, path))
                    {
                        if (path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete)
                            passCount++;
                    }
                }
            }

            if (_settings.EnableDebugLog)
                Debug.Log($"[LaneMapGenerator] Lane path validation: {passCount}/{_lanes.Count} lanes passable");
        }

        // ===== NavMesh =====

        private void BakeNavMesh()
        {
            if (!_settings.UseRuntimeNavMeshBake) return;

            var surface = _parent.GetComponent<Unity.AI.Navigation.NavMeshSurface>();
            if (surface == null)
                surface = _parent.gameObject.AddComponent<Unity.AI.Navigation.NavMeshSurface>();

            surface.collectObjects = Unity.AI.Navigation.CollectObjects.Children;
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
        }

        // ===== Events =====

        private void PublishMapGenerated()
        {
            if (!EventBus.HasInstance) return;
            EventBus.instance.Publish(new OnMapGenerated
            {
                Seed = _currentSeed,
                ModuleCount = _placedModules.Count,
                GroundTileCount = _groundTileCount,
                MapRadius = Mathf.Min(_settings.MapLength, _settings.MapWidth) * 0.5f
            });
        }

        // ===== Helpers =====

    }
}
