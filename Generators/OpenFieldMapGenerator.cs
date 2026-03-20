using UnityEngine;
using System;
using System.Collections.Generic;
using System.Linq;
using NetcodeFramework.EventSystem;

namespace GenreFramework.Procedural
{
    /// <summary>
    /// Open Field 토폴로지 맵 생성기.
    /// 넓은 지형 + POI(관심 지점) 분산 배치.
    /// Poisson Disk Sampling으로 POI 균등 분포.
    /// </summary>
    public class OpenFieldMapGenerator : IMapGenerator
    {
        private readonly OpenFieldMapSettings _settings;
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

        private List<Vector3> _poiPositions;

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
        internal List<Vector3> POIsForEditor => _poiPositions;

        public OpenFieldMapGenerator(OpenFieldMapSettings settings, Transform parent)
        {
            _settings = settings;
            _parent = parent;
        }

        public void Generate(int seed)
        {
            Clear();
            _currentSeed = seed;
            _rng = new System.Random(seed);

            // Step 1: POI 위치 결정 (Poisson Disk Sampling)
            _poiPositions = PoissonDiskSampler.Sample(
                _settings.MapWidth, _settings.MapHeight,
                _settings.PoiMinSpacing, _rng,
                center: _parent.position);

            // POI 수 제한
            if (_poiPositions.Count > _settings.PoiCount)
                _poiPositions = _poiPositions.GetRange(0, _settings.PoiCount);

            // Step 2: Zone Provider (POI 중심 기반)
            _zoneProvider = new RectZoneProvider(_settings.MapWidth, _settings.MapHeight, _settings.CoreRadius);
            _spatialGrid = new SpatialGrid(_settings.CellSize * 4f);

            // Step 3: Ground 타일 (전체 맵)
            PlaceGroundTiles();

            // Step 4: POI 주변 장애물/장식 배치
            PlacePOIModules();

            // Step 5: 지형 장식 (Scatter — terrainDensity 기반)
            PlaceTerrainDecoration();

            // Step 6: 외벽
            var context = CreateContext();
            if (_settings.ActiveStrategies.HasFlag(ObstaclePlacementStrategy.PerimeterWall))
            {
                var wall = new PerimeterWallStrategy();
                int placed = wall.Place(context);
                if (_settings.EnableDebugLog)
                    Debug.Log($"[OpenFieldMapGenerator] PerimeterWall: {placed}");
            }

            // Step 7: NavMesh Bake
            MapGeneratorHelper.BakeNavMesh(_parent, _settings.UseRuntimeNavMeshBake);

            // Step 8: 이벤트
            _isGenerated = true;
            PublishMapGenerated();

            if (_settings.EnableDebugLog)
            {
                Debug.Log($"[OpenFieldMapGenerator] Generated: seed={seed}, POIs={_poiPositions.Count}, groundTiles={_groundTileCount}, overlay={_placedModules.Count - _groundTileCount}");
                var metrics = MapMetrics.Analyze(_placedModules, _settings, _parent);
                Debug.Log($"[OpenFieldMapGenerator] Metrics: {metrics}");
            }
        }

        public void Clear()
        {
            foreach (var placed in _placedModules)
                if (placed.Instance != null)
                    MapGeneratorHelper.SafeDestroy(placed.Instance);
            _placedModules.Clear();
            _occupiedCells.Clear();
            _modulePlacedCount.Clear();
            _spatialGrid?.Clear();
            _groundTileCount = 0;
            _poiPositions = null;

            for (int i = _parent.childCount - 1; i >= 0; i--)
                MapGeneratorHelper.SafeDestroy(_parent.GetChild(i).gameObject);

            _isGenerated = false;
            if (EventBus.HasInstance) EventBus.instance.Publish(new OnMapCleared());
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
                if (placed.WorldBounds.Contains(worldPosition))
                    return placed.Data.IsPlaceable;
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
            var halfW = Mathf.CeilToInt(_settings.MapWidth * 0.5f / cell);
            var halfH = Mathf.CeilToInt(_settings.MapHeight * 0.5f / cell);

            for (int gx = -halfW; gx <= halfW; gx++)
            {
                for (int gz = -halfH; gz <= halfH; gz++)
                {
                    var worldPos = new Vector3(gx * cell, 0f, gz * cell) + center;
                    _occupiedCells.Add(new Vector2Int(gx, gz));

                    // POI 근처면 다른 Ground 선택
                    bool nearPOI = false;
                    if (_poiPositions != null)
                    {
                        foreach (var poi in _poiPositions)
                        {
                            if (Vector3.Distance(worldPos, poi) < _settings.PoiRadius)
                            {
                                nearPOI = true;
                                break;
                            }
                        }
                    }

                    var ring = nearPOI ? ArenaRing.Core : ArenaRing.Middle;
                    var zone = nearPOI ? MapZone.Center : MapZone.Middle;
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
        }

        // ===== POI Modules =====

        private void PlacePOIModules()
        {
            if (_poiPositions == null) return;

            var overlayModules = _settings.ModulePool?
                .Where(m => m.Category != MapModuleCategory.Ground && m.Category != MapModuleCategory.Wall && m.Prefab != null)
                .ToList();
            if (overlayModules == null || overlayModules.Count == 0) return;

            var cell = _settings.CellSize;

            foreach (var poi in _poiPositions)
            {
                // POI 주변에 3~5개 모듈 배치
                int count = 3 + _rng.Next(3);
                for (int i = 0; i < count; i++)
                {
                    var angle = (float)(_rng.NextDouble() * 2.0 * Math.PI);
                    var dist = (float)(_rng.NextDouble() * _settings.PoiRadius * 0.8f);
                    var pos = poi + new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);
                    pos = SnapToGrid(pos, cell);

                    if (!IsInsideBounds(pos)) continue;

                    var module = MapGenerationContext.SelectWeightedStatic(overlayModules, _rng);
                    var bounds = new Bounds(pos, new Vector3(cell * module.GridSize.x, 4f, cell * module.GridSize.y));

                    if (!_spatialGrid.HasCollision(bounds, MapModuleCategory.Ground))
                    {
                        var rotation = SmartRotation.Calculate(module, pos, _parent.position, Vector3.forward, _rng);
                        var instance = UnityEngine.Object.Instantiate(module.Prefab, pos, rotation, _parent);
                        instance.name = $"POI_{_poiPositions.IndexOf(poi)}_{i}";

                        MapGeneratorHelper.SnapToGround(instance, pos);

                        var placed = new PlacedModule
                        {
                            Instance = instance,
                            Data = module,
                            WorldBounds = bounds,
                            Zone = MapZone.Center
                        };
                        _placedModules.Add(placed);
                        _spatialGrid.Insert(placed);
                    }
                }
            }
        }

        // ===== Terrain Decoration =====

        private void PlaceTerrainDecoration()
        {
            var decoModules = _settings.ModulePool?
                .Where(m => m.Category == MapModuleCategory.Decoration && m.Prefab != null)
                .ToList();
            if (decoModules == null || decoModules.Count == 0) return;

            var cell = _settings.CellSize;
            var area = _settings.MapWidth * _settings.MapHeight;
            var targetCount = Mathf.RoundToInt(area * _settings.TerrainDensity / (cell * cell));
            int placed = 0;

            for (int i = 0; i < targetCount && placed < targetCount; i++)
            {
                var x = (float)(_rng.NextDouble() - 0.5) * _settings.MapWidth;
                var z = (float)(_rng.NextDouble() - 0.5) * _settings.MapHeight;
                var pos = SnapToGrid(_parent.position + new Vector3(x, 0f, z), cell);

                if (!IsInsideBounds(pos)) continue;

                var module = MapGenerationContext.SelectWeightedStatic(decoModules, _rng);
                var bounds = new Bounds(pos, new Vector3(cell, 2f, cell));

                if (!_spatialGrid.HasCollision(bounds, MapModuleCategory.Ground))
                {
                    var rotation = Quaternion.Euler(0f, (float)(_rng.NextDouble() * 360.0), 0f);
                    var instance = UnityEngine.Object.Instantiate(module.Prefab, pos, rotation, _parent);
                    instance.name = $"Terrain_{placed}";

                    MapGeneratorHelper.SnapToGround(instance, pos);

                    var p = new PlacedModule { Instance = instance, Data = module, WorldBounds = bounds, Zone = MapZone.Middle };
                    _placedModules.Add(p);
                    _spatialGrid.Insert(p);
                    placed++;
                }
            }

            if (_settings.EnableDebugLog)
                Debug.Log($"[OpenFieldMapGenerator] Terrain decoration: {placed}/{targetCount}");
        }

        // ===== Context =====

        private MapGenerationContext CreateContext() => new()
        {
            Settings = _settings,
            Rng = _rng,
            Parent = _parent,
            PlacedModules = _placedModules,
            OccupiedCells = _occupiedCells,
            ModulePlacedCount = _modulePlacedCount,
            ZoneProvider = _zoneProvider,
            PathReservation = null,
            SpatialGrid = _spatialGrid
        };

        // ===== Events =====

        private void PublishMapGenerated()
        {
            if (!EventBus.HasInstance) return;
            EventBus.instance.Publish(new OnMapGenerated
            {
                Seed = _currentSeed,
                ModuleCount = _placedModules.Count,
                GroundTileCount = _groundTileCount,
                MapRadius = Mathf.Min(_settings.MapWidth, _settings.MapHeight) * 0.5f
            });
        }

        private Vector3 SnapToGrid(Vector3 pos, float cell) => new(
            Mathf.Round(pos.x / cell) * cell,
            pos.y,
            Mathf.Round(pos.z / cell) * cell);
    }
}
