using UnityEngine;

namespace GenreFramework.Procedural
{
    [CreateAssetMenu(fileName = "TrackMapSettings",
        menuName = "NetcodeFramework/Procedural/TrackMapSettings")]
    public class TrackMapSettings : MapGeneratorSettings
    {
        [Header("=== Track ===")]
        [Tooltip("트랙 반경 (월드 유닛)")]
        [SerializeField] private float trackRadius = 40f;

        [Tooltip("트랙 폭 (월드 유닛)")]
        [SerializeField] private float trackWidth = 8f;

        [Tooltip("체크포인트 수")]
        [SerializeField] private int checkpointCount = 8;

        [Tooltip("트랙 곡선 변형도")]
        [Range(0f, 1f)]
        [SerializeField] private float trackVariation = 0.3f;

        [Header("=== Core ===")]
        [SerializeField] private float coreRadius = 5f;

        // Properties
        public float TrackRadius => trackRadius;
        public float TrackWidth => trackWidth;
        public int CheckpointCount => checkpointCount;
        public float TrackVariation => trackVariation;
        public float CoreRadius => coreRadius;

        public override float GetMaxReach()
            => (trackRadius + trackWidth) * PathReachRatio;

        public override bool IsInsideMap(Vector3 offset)
            => new Vector2(offset.x, offset.z).magnitude <= trackRadius + trackWidth * 2f;

        public override float GetMapWidth() => (trackRadius + trackWidth) * 2f;
        public override float GetMapHeight() => (trackRadius + trackWidth) * 2f;
        public override float GetCoreRadius() => coreRadius;

        public override void DrawEditorGizmos(Vector3 center)
        {
#if UNITY_EDITOR
            Gizmos.color = new Color(1f, 0.4f, 0f, 0.15f);
            DrawCircle(center, trackRadius - trackWidth * 0.5f);
            DrawCircle(center, trackRadius + trackWidth * 0.5f);
#endif
        }

#if UNITY_EDITOR
        private static void DrawCircle(Vector3 center, float radius)
        {
            const int segments = 64;
            var prev = center + new Vector3(radius, 0f, 0f);
            for (int i = 1; i <= segments; i++)
            {
                var angle = 2f * Mathf.PI * i / segments;
                var next = center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                Gizmos.DrawLine(prev, next);
                prev = next;
            }
        }
#endif
    }
}
