using UnityEngine;

namespace GenreFramework.Procedural
{
    [CreateAssetMenu(fileName = "OpenFieldMapSettings",
        menuName = "NetcodeFramework/Procedural/OpenFieldMapSettings")]
    public class OpenFieldMapSettings : MapGeneratorSettings
    {
        [Header("=== Map Size ===")]
        [Tooltip("맵 너비")]
        [SerializeField] private float mapWidth = 120f;

        [Tooltip("맵 높이")]
        [SerializeField] private float mapHeight = 120f;

        [Header("=== POI (Points of Interest) ===")]
        [Tooltip("POI 수 (마을, 동굴, 타워 등)")]
        [SerializeField] private int poiCount = 8;

        [Tooltip("POI 최소 간격 (월드 유닛)")]
        [SerializeField] private float poiMinSpacing = 15f;

        [Tooltip("POI 주변 Ground 변형 반경")]
        [SerializeField] private float poiRadius = 6f;

        [Header("=== Terrain ===")]
        [Tooltip("지형 변화 밀도 (나무, 바위 등)")]
        [Range(0f, 1f)]
        [SerializeField] private float terrainDensity = 0.08f;

        [Header("=== Core ===")]
        [Tooltip("맵 중앙 보호 반경")]
        [SerializeField] private float coreRadius = 5f;

        // Properties
        public float MapWidth => mapWidth;
        public float MapHeight => mapHeight;
        public int PoiCount => poiCount;
        public float PoiMinSpacing => poiMinSpacing;
        public float PoiRadius => poiRadius;
        public float TerrainDensity => terrainDensity;
        public float CoreRadius => coreRadius;

        public override float GetMaxReach()
            => Mathf.Min(mapWidth, mapHeight) * PathReachRatio * 0.5f;

        public override bool IsInsideMap(Vector3 offset)
            => Mathf.Abs(offset.x) <= mapWidth * 0.5f
            && Mathf.Abs(offset.z) <= mapHeight * 0.5f;

        public override float GetMapWidth() => mapWidth;
        public override float GetMapHeight() => mapHeight;
        public override float GetCoreRadius() => coreRadius;

        public override void DrawEditorGizmos(Vector3 center)
        {
#if UNITY_EDITOR
            Gizmos.color = new Color(0.2f, 0.7f, 0.3f, 0.15f);
            Gizmos.DrawWireCube(center, new Vector3(mapWidth, 0.1f, mapHeight));
#endif
        }
    }
}
