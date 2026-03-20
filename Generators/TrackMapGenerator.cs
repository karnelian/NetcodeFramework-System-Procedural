using UnityEngine;
using System;
using System.Collections.Generic;
using System.Linq;
using NetcodeFramework.EventSystem;

namespace GenreFramework.Procedural
{
    /// <summary>
    /// Track 토폴로지 맵 생성기.
    /// 원형 순환 트랙 + 체크포인트 + 외곽 장식.
    /// 레이싱, 리듬, 파티게임용.
    /// </summary>
    public class TrackMapGenerator : IMapGenerator
    {
        private readonly TrackMapSettings _settings;
        private readonly Transform _parent;

        private System.Random _rng;
        private int _currentSeed;
        private bool _isGenerated;

        private readonly List<PlacedModule> _placedModules = new();
        private int _groundTileCount;
        private readonly HashSet<Vector2Int> _occupiedCells = new();
        private readonly Dictionary<MapModuleData, int> _modulePlacedCount = new();

        private List<Vector3> _checkpoints;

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
        internal List<Vector3> CheckpointsForEditor => _checkpoints;

        public TrackMapGenerator(TrackMapSettings settings, Transform parent)
        {
            _settings = settings;
            _parent = parent;
        }

        public void Generate(int seed)
        {
            Clear();
            _currentSeed = seed;
            _rng = new System.Random(seed);

            // Step 1: 트랙 경로 생성 (원형 + 변형)
            GenerateTrackPath();

            // Step 2: 트랙 Ground 타일 (도넛 형태)
            PlaceTrackGroundTiles();

            // Step 3: 트랙 외곽 장식
            PlaceDecoration();

            // Step 4: NavMesh
            MapGeneratorHelper.BakeNavMesh(_parent, _settings.UseRuntimeNavMeshBake);

            // Step 5: 이벤트
            _isGenerated = true;
            PublishMapGenerated();

            if (_settings.EnableDebugLog)
            {
                Debug.Log($"[TrackMapGenerator] Generated: seed={seed}, checkpoints={_checkpoints.Count}, groundTiles={_groundTileCount}, overlay={_placedModules.Count - _groundTileCount}");
                var metrics = MapMetrics.Analyze(_placedModules, _settings, _parent);
                Debug.Log($"[TrackMapGenerator] Metrics: {metrics}");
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
            _checkpoints = null;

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
            var dist = new Vector2(worldPosition.x - _parent.position.x, worldPosition.z - _parent.position.z).magnitude;
            var halfW = _settings.TrackWidth * 0.5f;
            return dist >= _settings.TrackRadius - halfW && dist <= _settings.TrackRadius + halfW;
        }

        // ===== Track Path =====

        private void GenerateTrackPath()
        {
            _checkpoints = new List<Vector3>();
            var center = _parent.position;

            for (int i = 0; i < _settings.CheckpointCount; i++)
            {
                var angle = 2f * Mathf.PI * i / _settings.CheckpointCount;
                // 변형: 반경에 랜덤 오프셋
                var radiusOffset = (float)(_rng.NextDouble() - 0.5) * _settings.TrackRadius * _settings.TrackVariation;
                var r = _settings.TrackRadius + radiusOffset;

                _checkpoints.Add(center + new Vector3(
                    Mathf.Cos(angle) * r,
                    0f,
                    Mathf.Sin(angle) * r));
            }
        }

        // ===== Ground =====

        private void PlaceTrackGroundTiles()
        {
            var groundModules = _settings.ModulePool?
                .Where(m => m.Category == MapModuleCategory.Ground && m.Prefab != null)
                .ToList();
            if (groundModules == null || groundModules.Count == 0) return;

            var cell = _settings.CellSize;
            var center = _parent.position;
            var outerR = _settings.TrackRadius + _settings.TrackWidth;
            var innerR = _settings.TrackRadius - _settings.TrackWidth;
            var gridRadius = Mathf.CeilToInt(outerR / cell);

            for (int gx = -gridRadius; gx <= gridRadius; gx++)
            {
                for (int gz = -gridRadius; gz <= gridRadius; gz++)
                {
                    var dist = new Vector2(gx * cell, gz * cell).magnitude;

                    // 도넛 형태: innerR ~ outerR 사이만
                    if (dist < innerR || dist > outerR) continue;

                    var worldPos = new Vector3(gx * cell, 0f, gz * cell) + center;
                    _occupiedCells.Add(new Vector2Int(gx, gz));

                    var module = MapGenerationContext.SelectWeightedStatic(groundModules, _rng);
                    var instance = UnityEngine.Object.Instantiate(module.Prefab, worldPos, Quaternion.identity, _parent);
                    instance.name = $"Track_{gx}_{gz}";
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
            }
        }

        // ===== Decoration =====

        private void PlaceDecoration()
        {
            var decoModules = _settings.ModulePool?
                .Where(m => (m.Category == MapModuleCategory.Decoration || m.Category == MapModuleCategory.Obstacle) && m.Prefab != null)
                .ToList();
            if (decoModules == null || decoModules.Count == 0) return;

            var cell = _settings.CellSize;
            var center = _parent.position;
            // 트랙 바깥과 안쪽에 장식 배치
            int placed = 0;
            int target = 30;

            for (int i = 0; i < target * 3 && placed < target; i++)
            {
                var angle = (float)(_rng.NextDouble() * 2.0 * Math.PI);
                // 안쪽 또는 바깥쪽 랜덤
                float r;
                if (_rng.NextDouble() > 0.5)
                    r = _settings.TrackRadius + _settings.TrackWidth + (float)(_rng.NextDouble() * _settings.TrackWidth);
                else
                    r = _settings.TrackRadius - _settings.TrackWidth - (float)(_rng.NextDouble() * _settings.TrackWidth * 0.5f);

                if (r < 2f) continue;

                var pos = center + new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r);
                pos = new Vector3(Mathf.Round(pos.x / cell) * cell, 0f, Mathf.Round(pos.z / cell) * cell);

                var module = MapGenerationContext.SelectWeightedStatic(decoModules, _rng);
                var rotation = Quaternion.Euler(0f, (float)(_rng.NextDouble() * 360), 0f);
                var instance = UnityEngine.Object.Instantiate(module.Prefab, pos, rotation, _parent);
                instance.name = $"Deco_{placed}";

                MapGeneratorHelper.SnapToGround(instance, pos);

                _placedModules.Add(new PlacedModule
                {
                    Instance = instance,
                    Data = module,
                    WorldBounds = new Bounds(pos, new Vector3(cell, 2f, cell)),
                    Zone = MapZone.Edge
                });
                placed++;
            }

            if (_settings.EnableDebugLog)
                Debug.Log($"[TrackMapGenerator] Decoration: {placed}");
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
                MapRadius = _settings.TrackRadius + _settings.TrackWidth
            });
        }
    }
}
