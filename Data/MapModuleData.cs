using UnityEngine;

namespace GenreFramework.Procedural
{
    [CreateAssetMenu(fileName = "MapModuleData",
        menuName = "NetcodeFramework/Procedural/MapModuleData")]
    public class MapModuleData : ScriptableObject
    {
        [Header("=== Module Identity ===")]
        [Tooltip("모듈 프리팹")]
        [SerializeField] private GameObject prefab;

        [Tooltip("모듈 카테고리")]
        [SerializeField] private MapModuleCategory category;

        [Tooltip("그리드 크기 (셀 단위)")]
        [SerializeField] private Vector2Int gridSize = Vector2Int.one;

        [Header("=== Placement Rules ===")]
        [Tooltip("배치 가능한 링 영역들")]
        [SerializeField] private ArenaRing[] allowedRings;

        [Tooltip("가중치 (높을수록 자주 등장)")]
        [SerializeField] private float weight = 1f;

        [Tooltip("최대 등장 횟수 (0 = 무제한)")]
        [SerializeField] private int maxCount;

        [Header("=== Smart Placement ===")]
        [Tooltip("배치 회전 타입")]
        [SerializeField] private PlacementType placementType = PlacementType.FreeRotation;

        [Tooltip("정면 방향 (로컬). 0,0,0이면 gridSize에서 자동 감지")]
        [SerializeField] private Vector3 frontDirection = Vector3.zero;

        [Tooltip("배치 가능 Zone들 (비어있으면 allowedRings에서 변환)")]
        [SerializeField] private MapZone[] allowedZones;

        [Header("=== Spacing ===")]
        [Tooltip("같은 종류 모듈 간 최소 거리 (셀 단위, 0=제한 없음)")]
        [SerializeField] private int minSpacing;

        [Header("=== Properties ===")]
        [Tooltip("NavMesh Walkable 여부")]
        [SerializeField] private bool isWalkable = true;

        [Tooltip("터렛 등 오브젝트 배치 가능 여부")]
        [SerializeField] private bool isPlaceable = true;

        [Header("=== Debug ===")]
        [SerializeField] private bool enableDebugLog;

        public GameObject Prefab => prefab;
        public MapModuleCategory Category => category;
        public Vector2Int GridSize => gridSize;
        public ArenaRing[] AllowedRings => allowedRings;
        public float Weight => weight;
        public int MaxCount => maxCount;
        public bool IsWalkable => isWalkable;
        public bool IsPlaceable => isPlaceable;
        public int MinSpacing => minSpacing;
        public PlacementType PlacementType => placementType;
        public Vector3 FrontDirection => frontDirection;
        public MapZone[] AllowedZones => allowedZones;
        public bool EnableDebugLog => enableDebugLog;
    }
}
