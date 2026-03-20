using UnityEngine;
using NetcodeFramework.Shared;

namespace GenreFramework.Procedural
{
    /// <summary>
    /// 절차적 맵 생성 오케스트레이터.
    /// MapGeneratorSettings(베이스) 참조 — 토폴로지 독립.
    /// </summary>
    public class ProceduralMapManager : MonoSingleton<ProceduralMapManager>, IManagerInitializable
    {
        [Header("=== Settings ===")]
        [Tooltip("맵 설정 SO (ArenaMapSettings 등)")]
        [SerializeField] private MapGeneratorSettings _settings;

        private IMapGenerator _generator;
        private bool _isInitialized;

        public IMapGenerator Generator => _generator;
        public bool IsMapGenerated => _generator?.IsGenerated ?? false;
        public int CurrentSeed => _generator?.CurrentSeed ?? 0;

        public void Initialize()
        {
            if (_isInitialized && _generator != null) return;

            if (_settings == null)
            {
                Debug.LogWarning($"[{GetType().Name}] Settings가 할당되지 않았습니다");
                return;
            }

            _isInitialized = true;

            // Settings 타입에 따라 적절한 Generator 생성
            _generator = _settings switch
            {
                ArenaMapSettings arenaSettings => new ArenaMapGenerator(arenaSettings, transform),
                LaneMapSettings laneSettings => new LaneMapGenerator(laneSettings, transform),
                DungeonMapSettings dungeonSettings => new DungeonMapGenerator(dungeonSettings, transform),
                OpenFieldMapSettings openFieldSettings => new OpenFieldMapGenerator(openFieldSettings, transform),
                GridBoardMapSettings gridBoardSettings => new GridBoardMapGenerator(gridBoardSettings, transform),
                TrackMapSettings trackSettings => new TrackMapGenerator(trackSettings, transform),
                _ => null
            };

            if (_generator == null)
            {
                Debug.LogError($"[{GetType().Name}] 지원하지 않는 Settings 타입: {_settings.GetType().Name}");
                return;
            }

            if (_settings.EnableDebugLog)
                Debug.Log($"[{GetType().Name}] Initialized with {_generator.GetType().Name}");
        }

        public void Generate(int seed)
        {
            if (_generator == null)
            {
                Debug.LogError($"[{GetType().Name}] Generator가 초기화되지 않았습니다");
                return;
            }
            _generator.Generate(seed);
        }

        public void GenerateRandom()
        {
            Generate(UnityEngine.Random.Range(0, int.MaxValue));
        }

        public void Clear()
        {
            _generator?.Clear();
        }

        public bool IsInsideBounds(Vector3 worldPosition)
        {
            return _generator?.IsInsideBounds(worldPosition) ?? false;
        }

        public MapZone GetZoneAt(Vector3 worldPosition)
        {
            return _generator?.GetZoneAt(worldPosition) ?? MapZone.Middle;
        }

        public bool IsPlaceableAt(Vector3 worldPosition)
            => _generator?.IsPlaceableAt(worldPosition) ?? false;

        public bool CanPlaceModule(Vector3 worldPosition, MapModuleData module)
            => _generator?.CanPlaceModule(worldPosition, module) ?? false;

        public PlacedModule? PlaceModuleAt(Vector3 worldPosition, MapModuleData module)
            => _generator?.PlaceModuleAt(worldPosition, module);

        public bool RemoveModuleAt(Vector3 worldPosition)
            => _generator?.RemoveModuleAt(worldPosition) ?? false;

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            if (_settings == null || !_settings.DrawGizmos) return;

            var center = transform.position;

            // 맵 형태 Gizmo
            _settings.DrawEditorGizmos(center);

            // Arena: 경로 셀 시각화
            if (_generator is ArenaMapGenerator arena)
            {
                var pathRes = arena.PathReservationForEditor;
                if (pathRes != null)
                {
                    var cell = _settings.CellSize;
                    Gizmos.color = new Color(0f, 0.8f, 1f, 0.25f);
                    foreach (var pathCell in pathRes.PathCells)
                    {
                        var worldPos = new Vector3(pathCell.x * cell, 0.05f, pathCell.y * cell) + center;
                        Gizmos.DrawCube(worldPos, new Vector3(cell * 0.9f, 0.02f, cell * 0.9f));
                    }

                    Gizmos.color = Color.cyan;
                    foreach (var dir in pathRes.PathDirections)
                        Gizmos.DrawLine(center, center + dir * _settings.GetMaxReach());
                }
            }
            // Dungeon: 방 + 복도 시각화
            else if (_generator is DungeonMapGenerator dungeon)
            {
                var rooms = dungeon.RoomsForEditor;
                if (rooms != null)
                {
                    var cell = _settings.CellSize;
                    var ds = _settings as DungeonMapSettings;
                    var gridW = ds != null ? ds.MapWidth * 0.5f : 40f;
                    var gridH = ds != null ? ds.MapHeight * 0.5f : 40f;

                    Gizmos.color = new Color(0.6f, 0.2f, 0.8f, 0.2f);
                    foreach (var room in rooms)
                    {
                        var roomCenter = center + new Vector3(
                            (room.x + room.width * 0.5f - gridW / cell) * cell,
                            0.1f,
                            (room.y + room.height * 0.5f - gridH / cell) * cell);
                        var roomSize = new Vector3(room.width * cell, 0.1f, room.height * cell);
                        Gizmos.DrawCube(roomCenter, roomSize);
                        Gizmos.DrawWireCube(roomCenter, roomSize);
                    }
                }
            }
            // Lane: 경로 라인 시각화
            else if (_generator is LaneMapGenerator lane)
            {
                var lanes = lane.LanesForEditor;
                if (lanes != null)
                {
                    Gizmos.color = Color.cyan;
                    foreach (var l in lanes)
                        for (int i = 0; i < l.Count - 1; i++)
                            Gizmos.DrawLine(l[i] + Vector3.up * 0.1f, l[i + 1] + Vector3.up * 0.1f);
                }
            }
        }
#endif
    }
}
