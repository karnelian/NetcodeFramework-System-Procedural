using UnityEngine;

namespace GenreFramework.Procedural
{
    public enum LaneDirection
    {
        LeftToRight,
        RightToLeft,
        BottomToTop,
        TopToBottom
    }

    [CreateAssetMenu(fileName = "LaneMapSettings",
        menuName = "NetcodeFramework/Procedural/LaneMapSettings")]
    public class LaneMapSettings : MapGeneratorSettings
    {
        [Header("=== Map Size ===")]
        [Tooltip("경로 방향 길이")]
        [SerializeField] private float mapLength = 80f;

        [Tooltip("경로 수직 방향 너비")]
        [SerializeField] private float mapWidth = 40f;

        [Header("=== Lane ===")]
        [Tooltip("레인 수")]
        [SerializeField] private int laneCount = 3;

        [Tooltip("레인 폭 (월드 유닛)")]
        [SerializeField] private float laneWidth = 4f;

        [Tooltip("곡선도 (0=직선, 1=최대 곡선)")]
        [Range(0f, 1f)]
        [SerializeField] private float laneCurve = 0.3f;

        [Tooltip("경로당 웨이포인트 수")]
        [SerializeField] private int waypointCount = 5;

        [Header("=== Direction ===")]
        [Tooltip("경로 진행 방향")]
        [SerializeField] private LaneDirection direction = LaneDirection.LeftToRight;

        [Header("=== Core Zone ===")]
        [Tooltip("시작/끝 지점 보호 반경")]
        [SerializeField] private float endpointRadius = 4f;

        // Properties
        public float MapLength => mapLength;
        public float MapWidth => mapWidth;
        public int LaneCount => laneCount;
        public float LaneWidth => laneWidth;
        public float LaneCurve => laneCurve;
        public int WaypointCount => waypointCount;
        public LaneDirection Direction => direction;
        public float EndpointRadius => endpointRadius;

        // === MapGeneratorSettings overrides ===

        public override float GetMaxReach()
            => Mathf.Min(mapLength, mapWidth) * PathReachRatio * 0.5f;

        public override bool IsInsideMap(Vector3 offset)
        {
            // Direction에 따라 Length/Width 축이 바뀜
            if (direction == LaneDirection.BottomToTop || direction == LaneDirection.TopToBottom)
                return Mathf.Abs(offset.x) <= mapWidth * 0.5f
                    && Mathf.Abs(offset.z) <= mapLength * 0.5f;

            return Mathf.Abs(offset.x) <= mapLength * 0.5f
                && Mathf.Abs(offset.z) <= mapWidth * 0.5f;
        }

        public override float GetMapWidth() => (direction == LaneDirection.BottomToTop || direction == LaneDirection.TopToBottom) ? mapWidth : mapLength;
        public override float GetMapHeight() => (direction == LaneDirection.BottomToTop || direction == LaneDirection.TopToBottom) ? mapLength : mapWidth;
        public override float GetCoreRadius() => endpointRadius;

        public override void DrawEditorGizmos(Vector3 center)
        {
#if UNITY_EDITOR
            // 맵 경계
            Gizmos.color = new Color(1f, 0.5f, 0f, 0.15f);
            var cubeSize = (direction == LaneDirection.BottomToTop || direction == LaneDirection.TopToBottom)
                ? new Vector3(mapWidth, 0.1f, mapLength)
                : new Vector3(mapLength, 0.1f, mapWidth);
            Gizmos.DrawWireCube(center, cubeSize);

            // 시작/끝 영역
            Gizmos.color = new Color(0f, 1f, 0f, 0.2f);
            var halfLen = mapLength * 0.5f;
            if (direction == LaneDirection.LeftToRight || direction == LaneDirection.RightToLeft)
            {
                Gizmos.DrawWireSphere(center + Vector3.left * halfLen, endpointRadius);
                Gizmos.DrawWireSphere(center + Vector3.right * halfLen, endpointRadius);
            }
            else
            {
                Gizmos.DrawWireSphere(center + Vector3.back * halfLen, endpointRadius);
                Gizmos.DrawWireSphere(center + Vector3.forward * halfLen, endpointRadius);
            }
#endif
        }
    }
}
