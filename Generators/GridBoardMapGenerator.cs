using UnityEngine;
using System;
using System.Collections.Generic;
using System.Linq;
using NetcodeFramework.EventSystem;

namespace GenreFramework.Procedural
{
    /// <summary>
    /// Grid Board 토폴로지 맵 생성기.
    /// 정사각 타일 보드 + 장애물/위험 셀 랜덤 배치.
    /// SRPG, 4X, 오토배틀러, 보드게임용.
    /// </summary>
    public class GridBoardMapGenerator : IMapGenerator
    {
        private readonly GridBoardMapSettings _settings;
        private readonly Transform _parent;

        private System.Random _rng;
        private int _currentSeed;
        private bool _isGenerated;

        private readonly List<PlacedModule> _placedModules = new();
        private int _groundTileCount;
        private readonly HashSet<Vector2Int> _occupiedCells = new();
        private readonly Dictionary<MapModuleData, int> _modulePlacedCount = new();

        // 보드 셀 타입 맵
        private CellType[,] _board;

        public bool IsGenerated => _isGenerated;
        public int CurrentSeed => _currentSeed;
        public IReadOnlyList<PlacedModule> GetPlacedModules() => _placedModules.AsReadOnly();
        public int GroundTileCount => _groundTileCount;
        public MapGeneratorSettings GetSettings() => _settings;
        public float CellSize => _settings.CellSize;

        public bool CanPlaceModule(Vector3 worldPosition, MapModuleData module)
            => MapGeneratorHelper.CanPlaceModule(worldPosition, module, _settings, _parent, null, _placedModules);

        public PlacedModule? PlaceModuleAt(Vector3 worldPosition, MapModuleData module)
            => MapGeneratorHelper.PlaceModuleAt(worldPosition, module, _settings, _parent, null, _placedModules, _modulePlacedCount, null);

        public bool RemoveModuleAt(Vector3 worldPosition)
            => MapGeneratorHelper.RemoveModuleAt(worldPosition, _settings.CellSize, _placedModules, null);
        internal CellType[,] BoardForEditor => _board;

        public enum CellType { Ground, Obstacle, Hazard }

        public GridBoardMapGenerator(GridBoardMapSettings settings, Transform parent)
        {
            _settings = settings;
            _parent = parent;
        }

        public void Generate(int seed)
        {
            Clear();
            _currentSeed = seed;
            _rng = new System.Random(seed);

            var w = _settings.BoardWidth;
            var h = _settings.BoardHeight;

            // Step 1: 보드 셀 타입 결정
            _board = new CellType[w, h];
            GenerateBoard(w, h);

            // Step 2: 타일 배치
            PlaceTiles(w, h);

            // Step 3: NavMesh Bake
            MapGeneratorHelper.BakeNavMesh(_parent, _settings.UseRuntimeNavMeshBake);

            // Step 4: 이벤트
            _isGenerated = true;
            PublishMapGenerated();

            if (_settings.EnableDebugLog)
            {
                int obstacles = 0, hazards = 0;
                for (int x = 0; x < w; x++)
                    for (int y = 0; y < h; y++)
                    {
                        if (_board[x, y] == CellType.Obstacle) obstacles++;
                        if (_board[x, y] == CellType.Hazard) hazards++;
                    }
                Debug.Log($"[GridBoardMapGenerator] Generated: seed={seed}, board={w}x{h}, obstacles={obstacles}, hazards={hazards}, tiles={_placedModules.Count}");
                var metrics = MapMetrics.Analyze(_placedModules, _settings, _parent);
                Debug.Log($"[GridBoardMapGenerator] Metrics: {metrics}");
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
            _groundTileCount = 0;
            _board = null;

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

        public MapZone GetZoneAt(Vector3 worldPosition) => MapZone.Center;

        public bool IsPlaceableAt(Vector3 worldPosition)
        {
            if (!IsInsideBounds(worldPosition)) return false;
            var cell = WorldToBoard(worldPosition);
            if (cell.x < 0 || cell.x >= _settings.BoardWidth || cell.y < 0 || cell.y >= _settings.BoardHeight)
                return false;
            return _board != null && _board[cell.x, cell.y] == CellType.Ground;
        }

        // ===== Board Generation =====

        private void GenerateBoard(int w, int h)
        {
            // 전부 Ground로 초기화
            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                    _board[x, y] = CellType.Ground;

            var centerX = w / 2;
            var centerY = h / 2;
            var safeR = _settings.SafeCenterRadius;

            // 장애물 배치
            var obstacleCount = Mathf.RoundToInt(w * h * _settings.ObstacleRate);
            for (int i = 0; i < obstacleCount; i++)
            {
                int tries = 0;
                while (tries < 20)
                {
                    var x = _rng.Next(w);
                    var y = _rng.Next(h);
                    // 중앙 보호
                    if (Mathf.Abs(x - centerX) <= safeR && Mathf.Abs(y - centerY) <= safeR) { tries++; continue; }
                    if (_board[x, y] == CellType.Ground)
                    {
                        _board[x, y] = CellType.Obstacle;
                        break;
                    }
                    tries++;
                }
            }

            // 위험 셀 배치
            var hazardCount = Mathf.RoundToInt(w * h * _settings.HazardRate);
            for (int i = 0; i < hazardCount; i++)
            {
                int tries = 0;
                while (tries < 20)
                {
                    var x = _rng.Next(w);
                    var y = _rng.Next(h);
                    if (Mathf.Abs(x - centerX) <= safeR && Mathf.Abs(y - centerY) <= safeR) { tries++; continue; }
                    if (_board[x, y] == CellType.Ground)
                    {
                        _board[x, y] = CellType.Hazard;
                        break;
                    }
                    tries++;
                }
            }
        }

        // ===== Tile Placement =====

        private void PlaceTiles(int w, int h)
        {
            var groundModules = _settings.ModulePool?.Where(m => m.Category == MapModuleCategory.Ground && m.Prefab != null).ToList();
            var obstacleModules = _settings.ModulePool?.Where(m => m.Category == MapModuleCategory.Obstacle && m.Prefab != null).ToList();
            var hazardModules = _settings.ModulePool?.Where(m => m.Category == MapModuleCategory.Hazard && m.Prefab != null).ToList();

            var tile = _settings.TileSize;
            var center = _parent.position;
            var halfW = w * tile * 0.5f;
            var halfH = h * tile * 0.5f;

            for (int x = 0; x < w; x++)
            {
                for (int y = 0; y < h; y++)
                {
                    var worldPos = center + new Vector3(
                        -halfW + (x + 0.5f) * tile,
                        0f,
                        -halfH + (y + 0.5f) * tile);

                    var cellType = _board[x, y];
                    MapModuleData module;
                    MapModuleCategory cat;

                    switch (cellType)
                    {
                        case CellType.Obstacle:
                            if (obstacleModules == null || obstacleModules.Count == 0) continue;
                            module = MapGenerationContext.SelectWeightedStatic(obstacleModules, _rng);
                            cat = MapModuleCategory.Obstacle;
                            break;
                        case CellType.Hazard:
                            if (hazardModules == null || hazardModules.Count == 0) continue;
                            module = MapGenerationContext.SelectWeightedStatic(hazardModules, _rng);
                            cat = MapModuleCategory.Hazard;
                            break;
                        default:
                            if (groundModules == null || groundModules.Count == 0) continue;
                            module = MapGenerationContext.SelectWeightedStatic(groundModules, _rng);
                            cat = MapModuleCategory.Ground;
                            break;
                    }

                    var instance = UnityEngine.Object.Instantiate(module.Prefab, worldPos, Quaternion.identity, _parent);
                    instance.name = $"{cellType}_{x}_{y}";
                    instance.isStatic = true;
                    MapGeneratorHelper.FitToCellSize(instance, tile);

                    // Obstacle/Hazard Y 오프셋
                    if (cellType != CellType.Ground)
                    {
                        MapGeneratorHelper.SnapToGround(instance, worldPos);
                    }

                    _placedModules.Add(new PlacedModule
                    {
                        Instance = instance,
                        Data = module,
                        WorldBounds = new Bounds(worldPos, new Vector3(tile, cat == MapModuleCategory.Ground ? 0.2f : 4f, tile)),
                        Zone = MapZone.Center
                    });

                    if (cat == MapModuleCategory.Ground) _groundTileCount++;
                }
            }
        }

        // ===== Helpers =====

        private Vector2Int WorldToBoard(Vector3 worldPos)
        {
            var tile = _settings.TileSize;
            var halfW = _settings.BoardWidth * tile * 0.5f;
            var halfH = _settings.BoardHeight * tile * 0.5f;
            var offset = worldPos - _parent.position;
            return new Vector2Int(
                Mathf.FloorToInt((offset.x + halfW) / tile),
                Mathf.FloorToInt((offset.z + halfH) / tile));
        }

        private void PublishMapGenerated()
        {
            if (!EventBus.HasInstance) return;
            EventBus.instance.Publish(new OnMapGenerated
            {
                Seed = _currentSeed,
                ModuleCount = _placedModules.Count,
                GroundTileCount = _groundTileCount,
                MapRadius = Mathf.Min(_settings.BoardWidth, _settings.BoardHeight) * _settings.TileSize * 0.5f
            });
        }
    }
}
