using UnityEngine;

namespace GenreFramework.Procedural
{
    /// <summary>
    /// 맵 생성기 공통 설정 베이스.
    /// 모든 토폴로지(Arena, Dungeon, Lane 등)가 공유하는 설정.
    /// 토폴로지별 Settings는 이 클래스를 상속한다.
    /// </summary>
    public abstract class MapGeneratorSettings : ScriptableObject
    {
        /// <summary>경로 검증 범위 비율 (맵 최대 반경 대비)</summary>
        public const float PathReachRatio = 0.7f;
        [Header("=== Module Pool ===")]
        [Tooltip("배치 가능한 모듈 데이터 목록")]
        [SerializeField] private MapModuleData[] modulePool;

        [Header("=== Grid ===")]
        [Tooltip("그리드 셀 크기")]
        [SerializeField] private float cellSize = 2f;

        [Header("=== Obstacle Strategy ===")]
        [Tooltip("활성 Obstacle 배치 전략 (복합 선택 가능)")]
        [SerializeField] private ObstaclePlacementStrategy activeStrategies = ObstaclePlacementStrategy.Scatter;

        [Header("=== Placement ===")]
        [Tooltip("모듈 간 최소 간격 (월드 유닛)")]
        [SerializeField] private float moduleMargin = 1f;

        [Tooltip("배치 실패 시 재시도 횟수")]
        [SerializeField] private int maxRetries = 10;

        [Header("=== PerimeterWall Settings ===")]
        [Tooltip("외곽 벽 두께 (셀 수)")]
        [SerializeField] private int wallThickness = 1;

        [Tooltip("벽에 사용할 모듈 카테고리")]
        [SerializeField] private MapModuleCategory wallCategory = MapModuleCategory.Wall;

        [Header("=== Cluster Settings ===")]
        [Tooltip("군집당 모듈 수")]
        [SerializeField] private int clusterSize = 4;

        [Tooltip("군집 수")]
        [SerializeField] private int clusterCount = 5;

        [Tooltip("군집 내 모듈 간격 배율")]
        [SerializeField] private float clusterSpread = 1.5f;

        [Header("=== Path Validation ===")]
        [Tooltip("경로 검증 활성화")]
        [SerializeField] private bool enablePathValidation = true;

        [Header("=== NavMesh ===")]
        [Tooltip("런타임 NavMesh Bake 사용 여부")]
        [SerializeField] private bool useRuntimeNavMeshBake = true;

        [Header("=== Debug ===")]
        [SerializeField] private bool enableDebugLog;
        [SerializeField] private bool drawGizmos = true;

        // === Public Properties ===
        public MapModuleData[] ModulePool => modulePool;
        public float CellSize => cellSize;
        public ObstaclePlacementStrategy ActiveStrategies => activeStrategies;
        public float ModuleMargin => moduleMargin;
        public int MaxRetries => maxRetries;
        public int WallThickness => wallThickness;
        public MapModuleCategory WallCategory => wallCategory;
        public int ClusterSize => clusterSize;
        public int ClusterCount => clusterCount;
        public float ClusterSpread => clusterSpread;
        public bool EnablePathValidation => enablePathValidation;
        public bool UseRuntimeNavMeshBake => useRuntimeNavMeshBake;
        public bool EnableDebugLog => enableDebugLog;
        public bool DrawGizmos => drawGizmos;

        // === Abstract: 토폴로지별 구현 ===

        /// <summary>맵 경계의 최대 도달 범위 (PathValidator용)</summary>
        public abstract float GetMaxReach();

        /// <summary>좌표가 맵 내부인지 판정</summary>
        public abstract bool IsInsideMap(Vector3 offset);

        /// <summary>코어존(중앙 보호 영역) 반경</summary>
        public abstract float GetCoreRadius();

        /// <summary>에디터 Gizmo 그리기</summary>
        public abstract void DrawEditorGizmos(Vector3 center);

        /// <summary>맵 실제 너비 (PerimeterWall, MapMetrics용)</summary>
        public virtual float GetMapWidth() => GetMaxReach() / PathReachRatio * 2f;

        /// <summary>맵 실제 높이</summary>
        public virtual float GetMapHeight() => GetMaxReach() / PathReachRatio * 2f;

        /// <summary>모듈이 벽 안쪽에 들어가는지 확인</summary>
        public virtual bool IsInsideWalls(Vector3 offset, float halfX, float halfZ)
        {
            var wallInset = WallThickness * CellSize + CellSize * 0.5f;
            var safeHalfW = GetMapWidth() * 0.5f - wallInset;
            var safeHalfH = GetMapHeight() * 0.5f - wallInset;
            return Mathf.Abs(offset.x) + halfX <= safeHalfW
                && Mathf.Abs(offset.z) + halfZ <= safeHalfH;
        }
    }
}
