using UnityEngine;

namespace GenreFramework.Procedural
{
    [CreateAssetMenu(fileName = "DungeonMapSettings",
        menuName = "NetcodeFramework/Procedural/DungeonMapSettings")]
    public class DungeonMapSettings : MapGeneratorSettings
    {
        [Header("=== Map Size ===")]
        [Tooltip("맵 너비 (월드 유닛)")]
        [SerializeField] private float mapWidth = 80f;

        [Tooltip("맵 높이 (월드 유닛)")]
        [SerializeField] private float mapHeight = 80f;

        [Header("=== BSP ===")]
        [Tooltip("방 최소 크기 (셀 단위)")]
        [SerializeField] private int minRoomSize = 6;

        [Tooltip("방 최대 크기 (셀 단위)")]
        [SerializeField] private int maxRoomSize = 14;

        [Tooltip("BSP 분할 깊이")]
        [SerializeField] private int bspDepth = 5;

        [Tooltip("리프 대비 방 크기 비율")]
        [Range(0.4f, 0.9f)]
        [SerializeField] private float roomPadding = 0.65f;

        [Header("=== Corridor ===")]
        [Tooltip("복도 폭 (셀 단위)")]
        [SerializeField] private int corridorWidth = 2;

        [Tooltip("MST 외 추가 복도 비율")]
        [Range(0f, 0.5f)]
        [SerializeField] private float extraCorridorRate = 0.15f;

        [Header("=== Room ===")]
        [Tooltip("방 중앙 보호 반경")]
        [SerializeField] private float coreRadius = 3f;

        // Properties
        public float MapWidth => mapWidth;
        public float MapHeight => mapHeight;
        public int MinRoomSize => minRoomSize;
        public int MaxRoomSize => maxRoomSize;
        public int BspDepth => bspDepth;
        public float RoomPadding => roomPadding;
        public int CorridorWidth => corridorWidth;
        public float ExtraCorridorRate => extraCorridorRate;
        public float CoreRadius => coreRadius;

        // === MapGeneratorSettings overrides ===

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
            Gizmos.color = new Color(0.6f, 0.2f, 0.8f, 0.15f);
            Gizmos.DrawWireCube(center, new Vector3(mapWidth, 0.1f, mapHeight));
#endif
        }
    }
}
