using UnityEngine;

namespace GenreFramework.Procedural
{
    /// <summary>
    /// Arena 토폴로지 전용 설정.
    /// MapShape(Circle/Rectangle) + Ring 개념 포함.
    /// </summary>
    [CreateAssetMenu(fileName = "ArenaMapSettings",
        menuName = "NetcodeFramework/Procedural/ArenaMapSettings")]
    public class ArenaMapSettings : MapGeneratorSettings
    {
        [Header("=== Map Shape ===")]
        [Tooltip("맵 형태")]
        [SerializeField] private MapShape mapShape = MapShape.Circle;

        [Header("=== Circle Dimensions ===")]
        [Tooltip("코어존 반경 (월드 유닛)")]
        [SerializeField] private float coreRadius = 8f;

        [Tooltip("Ring 1 (Inner) 외곽 반경")]
        [SerializeField] private float innerRadius = 20f;

        [Tooltip("Ring 2 (Middle) 외곽 반경")]
        [SerializeField] private float middleRadius = 35f;

        [Tooltip("Ring 3 (Outer) 외곽 반경")]
        [SerializeField] private float outerRadius = 50f;

        [Header("=== Rectangle Dimensions ===")]
        [Tooltip("사각형 맵 너비")]
        [SerializeField] private float mapWidth = 100f;

        [Tooltip("사각형 맵 높이")]
        [SerializeField] private float mapHeight = 100f;

        [Header("=== Scatter Density (Ring별) ===")]
        [Tooltip("Inner Ring 모듈 밀도 (0~1)")]
        [Range(0f, 1f)]
        [SerializeField] private float innerDensity = 0.3f;

        [Tooltip("Middle Ring 모듈 밀도 (0~1)")]
        [Range(0f, 1f)]
        [SerializeField] private float middleDensity = 0.5f;

        [Tooltip("Outer Ring 모듈 밀도 (0~1)")]
        [Range(0f, 1f)]
        [SerializeField] private float outerDensity = 0.4f;

        // === Arena 전용 Properties ===
        public MapShape MapShape => mapShape;
        public float CoreRadius => coreRadius;
        public float InnerRadius => innerRadius;
        public float MiddleRadius => middleRadius;
        public float OuterRadius => outerRadius;
        public float MapWidth => mapWidth;
        public float MapHeight => mapHeight;
        public float InnerDensity => innerDensity;
        public float MiddleDensity => middleDensity;
        public float OuterDensity => outerDensity;

        // === MapGeneratorSettings 구현 ===

        public override float GetMaxReach() => mapShape switch
        {
            MapShape.Circle => outerRadius * PathReachRatio,
            MapShape.Rectangle => Mathf.Min(mapWidth, mapHeight) * PathReachRatio * 0.5f,
            _ => outerRadius * PathReachRatio
        };

        public override bool IsInsideMap(Vector3 offset) => mapShape switch
        {
            MapShape.Circle => new Vector2(offset.x, offset.z).magnitude <= outerRadius,
            MapShape.Rectangle => Mathf.Abs(offset.x) <= mapWidth * 0.5f
                               && Mathf.Abs(offset.z) <= mapHeight * 0.5f,
            _ => false
        };

        public override float GetMapWidth() => mapShape == MapShape.Circle ? outerRadius * 2f : mapWidth;
        public override float GetMapHeight() => mapShape == MapShape.Circle ? outerRadius * 2f : mapHeight;
        public override bool IsInsideWalls(Vector3 offset, float halfX, float halfZ)
        {
            var wallInset = WallThickness * CellSize + CellSize * 0.5f;
            if (mapShape == MapShape.Circle)
            {
                var safeR = outerRadius - wallInset;
                var corners = new[] { offset + new Vector3(halfX,0,halfZ), offset + new Vector3(halfX,0,-halfZ), offset + new Vector3(-halfX,0,halfZ), offset + new Vector3(-halfX,0,-halfZ) };
                foreach (var c in corners) if (new Vector2(c.x,c.z).magnitude > safeR) return false;
                return true;
            }
            return base.IsInsideWalls(offset, halfX, halfZ);
        }
        public override float GetCoreRadius() => coreRadius;

        public override void DrawEditorGizmos(Vector3 center)
        {
#if UNITY_EDITOR
            if (mapShape == MapShape.Circle)
            {
                Gizmos.color = new Color(0f, 1f, 0f, 0.15f);
                DrawCircle(center, coreRadius);
                Gizmos.color = new Color(0f, 0.5f, 1f, 0.1f);
                DrawCircle(center, innerRadius);
                Gizmos.color = new Color(1f, 1f, 0f, 0.1f);
                DrawCircle(center, middleRadius);
                Gizmos.color = new Color(1f, 0f, 0f, 0.1f);
                DrawCircle(center, outerRadius);
            }
            else
            {
                Gizmos.color = new Color(1f, 0f, 0f, 0.15f);
                Gizmos.DrawWireCube(center, new Vector3(mapWidth, 0.1f, mapHeight));
            }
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
