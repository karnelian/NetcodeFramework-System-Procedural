using UnityEngine;
using System;
using System.Collections.Generic;
using System.Linq;
using NetcodeFramework.EventSystem;

namespace GenreFramework.Procedural
{
    /// <summary>
    /// Dungeon 토폴로지 맵 생성기.
    /// BSP 분할 → 방 생성 → 복도 연결 → Ground + 벽 + 장애물.
    /// </summary>
    public class DungeonMapGenerator : IMapGenerator
    {
        private readonly DungeonMapSettings _settings;
        private readonly Transform _parent;

        private System.Random _rng;
        private int _currentSeed;
        private bool _isGenerated;

        private readonly List<PlacedModule> _placedModules = new();
        private int _groundTileCount;
        private readonly HashSet<Vector2Int> _occupiedCells = new();
        private readonly Dictionary<MapModuleData, int> _modulePlacedCount = new();
        private SpatialGrid _spatialGrid;
        private DungeonZoneProvider _zoneProvider;

        private List<RectInt> _rooms;
        private List<CorridorGenerator.Corridor> _corridors;
        private HashSet<Vector2Int> _walkableCells;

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
        internal List<RectInt> RoomsForEditor => _rooms;
        internal List<CorridorGenerator.Corridor> CorridorsForEditor => _corridors;

        public DungeonMapGenerator(DungeonMapSettings settings, Transform parent)
        {
            _settings = settings;
            _parent = parent;
        }

        public void Generate(int seed)
        {
            Clear();
            _currentSeed = seed;
            _rng = new System.Random(seed);

            var cell = _settings.CellSize;
            var gridW = Mathf.FloorToInt(_settings.MapWidth / cell);
            var gridH = Mathf.FloorToInt(_settings.MapHeight / cell);

            // Step 1: BSP 분할 → 방 생성
            var tree = BSPGenerator.GenerateTree(gridW, gridH, _settings.BspDepth,
                _settings.MinRoomSize, _settings.MaxRoomSize, _settings.RoomPadding, _rng);

            _rooms = new List<RectInt>();
            CollectRooms(tree, _rooms);

            // Step 2: 복도 연결
            var siblingPairs = BSPGenerator.GetSiblingPairs(tree);
            _corridors = CorridorGenerator.Generate(siblingPairs, _settings.CorridorWidth,
                _settings.ExtraCorridorRate, _rooms, _rng);
            var corridorCells = CorridorGenerator.GetAllCorridorCells(_corridors);

            // Step 3: Zone + SpatialGrid
            _zoneProvider = new DungeonZoneProvider(_rooms, corridorCells,
                _settings.MapWidth, _settings.MapHeight, _settings.CellSize);
            _spatialGrid = new SpatialGrid(cell * 4f);

            // Walkable 셀 = 방 + 복도
            _walkableCells = new HashSet<Vector2Int>();
            foreach (var room in _rooms)
                for (int x = room.x; x < room.x + room.width; x++)
                    for (int y = room.y; y < room.y + room.height; y++)
                        _walkableCells.Add(new Vector2Int(x, y));
            foreach (var c in corridorCells)
                _walkableCells.Add(c);

            // Step 4: Ground 타일 (방 + 복도만)
            PlaceGroundTiles(gridW, gridH);

            // Step 5: 방 경계 벽 배치
            PlaceRoomWalls(gridW, gridH);

            // Step 6: 방 내부 장애물 (Cluster)
            var context = CreateContext();
            if (_settings.ActiveStrategies.HasFlag(ObstaclePlacementStrategy.Cluster))
            {
                var cluster = new ClusterStrategy();
                int placed = cluster.Place(context);
                if (_settings.EnableDebugLog)
                    Debug.Log($"[DungeonMapGenerator] Cluster: {placed} modules placed");
            }

            // Step 7: NavMesh Bake
            MapGeneratorHelper.BakeNavMesh(_parent, _settings.UseRuntimeNavMeshBake);

            // Step 7.5: 방 연결 검증
            ValidateRoomConnectivity(gridW, gridH);

            // Step 8: 이벤트
            _isGenerated = true;
            PublishMapGenerated();

            if (_settings.EnableDebugLog)
            {
                Debug.Log($"[DungeonMapGenerator] Generated: seed={seed}, rooms={_rooms.Count}, corridors={_corridors.Count}, groundTiles={_groundTileCount}, overlay={_placedModules.Count - _groundTileCount}");
                var metrics = MapMetrics.Analyze(_placedModules, _settings, _parent);
                Debug.Log($"[DungeonMapGenerator] Metrics: {metrics}");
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
            _rooms = null;
            _corridors = null;
            _walkableCells = null;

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

        private void PlaceGroundTiles(int gridW, int gridH)
        {
            var groundModules = _settings.ModulePool?
                .Where(m => m.Category == MapModuleCategory.Ground && m.Prefab != null)
                .ToList();
            if (groundModules == null || groundModules.Count == 0) return;

            var cell = _settings.CellSize;
            var center = _parent.position;
            var halfW = _settings.MapWidth * 0.5f;
            var halfH = _settings.MapHeight * 0.5f;

            foreach (var gridPos in _walkableCells)
            {
                var worldPos = new Vector3(
                    (gridPos.x - gridW * 0.5f) * cell,
                    0f,
                    (gridPos.y - gridH * 0.5f) * cell) + center;

                _occupiedCells.Add(gridPos);
                var module = MapGenerationContext.SelectWeightedStatic(groundModules, _rng);
                var instance = UnityEngine.Object.Instantiate(module.Prefab, worldPos, Quaternion.identity, _parent);
                instance.name = $"Ground_{gridPos.x}_{gridPos.y}";
                instance.isStatic = true;
                MapGeneratorHelper.FitToCellSize(instance, cell);

                _placedModules.Add(new PlacedModule
                {
                    Instance = instance,
                    Data = module,
                    WorldBounds = new Bounds(worldPos, new Vector3(cell, 0.2f, cell)),
                    Zone = MapZone.Center
                });
                _groundTileCount++;
            }

            if (_settings.EnableDebugLog)
                Debug.Log($"[DungeonMapGenerator] Ground tiles: {_groundTileCount}");
        }

        // ===== Room Connectivity Validation =====

        private void ValidateRoomConnectivity(int gridW, int gridH)
        {
            if (_rooms == null || _rooms.Count < 2) return;

            var cell = _settings.CellSize;
            var center = _parent.position;
            int passCount = 0;

            var firstRoom = _rooms[0];
            var firstCenter = center + new Vector3(
                (firstRoom.x + firstRoom.width * 0.5f - gridW * 0.5f) * cell,
                0.5f,
                (firstRoom.y + firstRoom.height * 0.5f - gridH * 0.5f) * cell);

            for (int i = 1; i < _rooms.Count; i++)
            {
                var room = _rooms[i];
                var roomCenter = center + new Vector3(
                    (room.x + room.width * 0.5f - gridW * 0.5f) * cell,
                    0.5f,
                    (room.y + room.height * 0.5f - gridH * 0.5f) * cell);

                var path = new UnityEngine.AI.NavMeshPath();
                if (UnityEngine.AI.NavMesh.SamplePosition(firstCenter, out var startHit, 5f, UnityEngine.AI.NavMesh.AllAreas) &&
                    UnityEngine.AI.NavMesh.SamplePosition(roomCenter, out var endHit, 5f, UnityEngine.AI.NavMesh.AllAreas))
                {
                    if (UnityEngine.AI.NavMesh.CalculatePath(startHit.position, endHit.position, UnityEngine.AI.NavMesh.AllAreas, path))
                    {
                        if (path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete)
                            passCount++;
                    }
                }
            }

            if (_settings.EnableDebugLog)
                Debug.Log($"[DungeonMapGenerator] Room connectivity: {passCount}/{_rooms.Count - 1} rooms reachable from room 0");

            if (passCount < _rooms.Count - 1)
                Debug.LogWarning($"[DungeonMapGenerator] {_rooms.Count - 1 - passCount} rooms are isolated!");
        }

        // ===== Walls =====

        private void PlaceRoomWalls(int gridW, int gridH)
        {
            var wallModules = _settings.ModulePool?
                .Where(m => m.Category == MapModuleCategory.Wall && m.Prefab != null)
                .ToList();
            if (wallModules == null || wallModules.Count == 0) return;

            var cell = _settings.CellSize;
            var center = _parent.position;
            int wallCount = 0;

            // Walkable 셀의 인접 셀이 Non-walkable이면 벽 배치
            var wallCells = new HashSet<Vector2Int>();
            var directions = new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

            foreach (var walkable in _walkableCells)
            {
                foreach (var dir in directions)
                {
                    var neighbor = walkable + dir;
                    if (!_walkableCells.Contains(neighbor) && !wallCells.Contains(neighbor))
                    {
                        // 맵 범위 내인지 확인
                        if (neighbor.x < 0 || neighbor.x >= gridW || neighbor.y < 0 || neighbor.y >= gridH)
                            continue;

                        wallCells.Add(neighbor);
                    }
                }
            }

            foreach (var wallPos in wallCells)
            {
                var worldPos = new Vector3(
                    (wallPos.x - gridW * 0.5f) * cell,
                    0f,
                    (wallPos.y - gridH * 0.5f) * cell) + center;

                var module = MapGenerationContext.SelectWeightedStatic(wallModules, _rng);
                var instance = UnityEngine.Object.Instantiate(module.Prefab, worldPos, Quaternion.identity, _parent);
                instance.name = $"Wall_{wallPos.x}_{wallPos.y}";

                // Y 오프셋
                MapGeneratorHelper.SnapToGround(instance, worldPos);

                MapGeneratorHelper.FitToCellSize(instance, cell);

                _placedModules.Add(new PlacedModule
                {
                    Instance = instance,
                    Data = module,
                    WorldBounds = new Bounds(worldPos, new Vector3(cell, 4f, cell)),
                    Zone = MapZone.Edge
                });
                wallCount++;
            }

            if (_settings.EnableDebugLog)
                Debug.Log($"[DungeonMapGenerator] Walls: {wallCount}");
        }

        // ===== Strategy Context =====

        private MapGenerationContext CreateContext() => new()
        {
            Settings = _settings,
            Rng = _rng,
            Parent = _parent,
            PlacedModules = _placedModules,
            OccupiedCells = _occupiedCells,
            ModulePlacedCount = _modulePlacedCount,
            ZoneProvider = _zoneProvider,
            PathReservation = null, // 던전은 복도가 이미 보장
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

        // ===== Helpers =====

        private static void CollectRooms(BSPNode node, List<RectInt> rooms)
        {
            if (node == null) return;
            if (node.Room.HasValue) rooms.Add(node.Room.Value);
            CollectRooms(node.Left, rooms);
            CollectRooms(node.Right, rooms);
        }
    }
}
