using UnityEngine;
using System;
using System.Collections.Generic;
using System.Linq;
using NetcodeFramework.EventSystem;

namespace GenreFramework.Procedural
{
    public class ArenaMapGenerator : IMapGenerator
    {
        private readonly ArenaMapSettings _settings;
        private readonly Transform _parent;

        private System.Random _rng;
        private int _currentSeed;
        private bool _isGenerated;

        private readonly List<PlacedModule> _placedModules = new();
        private int _groundTileCount;

        private readonly HashSet<Vector2Int> _occupiedCells = new();
        private readonly Dictionary<MapModuleData, int> _modulePlacedCount = new();
        private IZoneProvider _zoneProvider;
        private PathReservation _pathReservation;
        private SpatialGrid _spatialGrid;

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
        internal PathReservation PathReservationForEditor => _pathReservation;

        public ArenaMapGenerator(ArenaMapSettings settings, Transform parent)
        {
            _settings = settings;
            _parent = parent;
        }

        public void Generate(int seed)
        {
            Clear();
            _currentSeed = seed;
            _rng = new System.Random(seed);

            _zoneProvider = CreateZoneProvider();
            _spatialGrid = new SpatialGrid(_settings.CellSize * 4f);

            PlaceGroundTiles();

            _pathReservation = new PathReservation();
            _pathReservation.Reserve(_settings, _parent.position, pathCount: 4, pathWidth: 3);

            var context = CreateContext();
            foreach (var strategy in GetActiveStrategies())
            {
                int placed = strategy.Place(context);
                if (_settings.EnableDebugLog)
                    Debug.Log($"[ArenaMapGenerator] Strategy {strategy.Name}: {placed} modules placed");
            }

            BakeNavMesh();

            if (_settings.EnablePathValidation)
                ValidateAndFixPaths();

            _isGenerated = true;
            PublishMapGenerated();

            if (_settings.EnableDebugLog)
            {
                var overlayCount = _placedModules.Count - _groundTileCount;
                Debug.Log($"[ArenaMapGenerator] Generated: seed={seed}, shape={_settings.MapShape}, groundTiles={_groundTileCount}, overlayModules={overlayCount}");
                var metrics = MapMetrics.Analyze(_placedModules, _settings, _parent);
                Debug.Log($"[ArenaMapGenerator] Metrics: {metrics}");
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

            for (int i = _parent.childCount - 1; i >= 0; i--)
                MapGeneratorHelper.SafeDestroy(_parent.GetChild(i).gameObject);

            _isGenerated = false;

            if (EventBus.HasInstance)
                EventBus.instance.Publish(new OnMapCleared());
        }

        public bool IsInsideBounds(Vector3 worldPosition)
        {
            var offset = worldPosition - _parent.position;
            return _settings.MapShape switch
            {
                MapShape.Circle => new Vector2(offset.x, offset.z).magnitude <= _settings.OuterRadius,
                MapShape.Rectangle => Mathf.Abs(offset.x) <= _settings.MapWidth * 0.5f
                                   && Mathf.Abs(offset.z) <= _settings.MapHeight * 0.5f,
                _ => false
            };
        }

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

            if (_settings.MapShape == MapShape.Circle)
            {
                var gridRadius = Mathf.CeilToInt(_settings.OuterRadius / cell);
                for (int gx = -gridRadius; gx <= gridRadius; gx++)
                    for (int gz = -gridRadius; gz <= gridRadius; gz++)
                    {
                        var dist = new Vector2(gx * cell, gz * cell).magnitude;
                        if (dist > _settings.OuterRadius) continue;
                        PlaceGroundTile(gx, gz, new Vector3(gx * cell, 0f, gz * cell) + center, groundModules);
                    }
            }
            else
            {
                var halfW = Mathf.CeilToInt(_settings.MapWidth * 0.5f / cell);
                var halfH = Mathf.CeilToInt(_settings.MapHeight * 0.5f / cell);
                for (int gx = -halfW; gx <= halfW; gx++)
                    for (int gz = -halfH; gz <= halfH; gz++)
                        PlaceGroundTile(gx, gz, new Vector3(gx * cell, 0f, gz * cell) + center, groundModules);
            }

            if (_settings.EnableDebugLog)
                Debug.Log($"[ArenaMapGenerator] Ground tiles: {_groundTileCount} (shape={_settings.MapShape}, cellSize={cell})");
        }

        private void PlaceGroundTile(int gx, int gz, Vector3 worldPos, List<MapModuleData> groundModules)
        {
            var cell = _settings.CellSize;
            _occupiedCells.Add(new Vector2Int(gx, gz));

            var ring = DistanceToRing(worldPos);
            var zone = RingToZone(ring);
            var zoneFiltered = groundModules
                .Where(m => m.AllowedRings == null || m.AllowedRings.Length == 0 || m.AllowedRings.Contains(ring))
                .ToList();
            var module = SelectWeightedFromList(zoneFiltered.Count > 0 ? zoneFiltered : groundModules);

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

        private ArenaRing DistanceToRing(Vector3 worldPos)
        {
            var dist = new Vector2(worldPos.x - _parent.position.x, worldPos.z - _parent.position.z).magnitude;
            if (dist <= _settings.CoreRadius) return ArenaRing.Core;
            if (dist <= _settings.InnerRadius) return ArenaRing.Inner;
            if (dist <= _settings.MiddleRadius) return ArenaRing.Middle;
            return ArenaRing.Outer;
        }

        // ===== Strategy =====

        private IZoneProvider CreateZoneProvider() => _settings.MapShape switch
        {
            MapShape.Circle => new CircleZoneProvider(
                _settings.CoreRadius, _settings.InnerRadius,
                _settings.MiddleRadius, _settings.OuterRadius),
            MapShape.Rectangle => new RectZoneProvider(
                _settings.MapWidth, _settings.MapHeight, _settings.CoreRadius),
            _ => new CircleZoneProvider(
                _settings.CoreRadius, _settings.InnerRadius,
                _settings.MiddleRadius, _settings.OuterRadius)
        };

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

        private void ValidateAndFixPaths()
        {
            const int maxAttempts = 5;
            for (int i = 0; i < maxAttempts; i++)
            {
                if (PathValidator.Validate(_settings, _parent))
                {
                    if (_settings.EnableDebugLog)
                        Debug.Log($"[ArenaMapGenerator] Path validation passed (attempt {i + 1})");
                    return;
                }

                var lastOverlay = _placedModules.FindLastIndex(m =>
                    m.Data.Category != MapModuleCategory.Ground && m.Data.Category != MapModuleCategory.Wall);
                if (lastOverlay < 0) break;

                MapGeneratorHelper.SafeDestroy(_placedModules[lastOverlay].Instance);
                _placedModules.RemoveAt(lastOverlay);
                BakeNavMesh();
            }
            Debug.LogWarning("[ArenaMapGenerator] Path validation failed after max attempts");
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
                MapRadius = _settings.MapShape == MapShape.Circle
                    ? _settings.OuterRadius
                    : Mathf.Min(_settings.MapWidth, _settings.MapHeight) * 0.5f
            });
        }

        public MapZone GetZoneAt(Vector3 worldPosition)
            => _zoneProvider?.GetZone(worldPosition, _parent.position) ?? MapZone.Middle;

        private static MapZone RingToZone(ArenaRing ring) => ring switch
        {
            ArenaRing.Core => MapZone.Center,
            ArenaRing.Inner => MapZone.Inner,
            ArenaRing.Middle => MapZone.Middle,
            ArenaRing.Outer => MapZone.Edge,
            _ => MapZone.Middle
        };

        // ===== Helpers =====

        private MapModuleData SelectWeightedFromList(List<MapModuleData> candidates)
            => MapGenerationContext.SelectWeightedStatic(candidates, _rng);
    }
}
