using UnityEngine;

namespace GenreFramework.Procedural
{
    [CreateAssetMenu(fileName = "GridBoardMapSettings",
        menuName = "NetcodeFramework/Procedural/GridBoardMapSettings")]
    public class GridBoardMapSettings : MapGeneratorSettings
    {
        [Header("=== Board Size ===")]
        [Tooltip("보드 가로 셀 수")]
        [SerializeField] private int boardWidth = 10;

        [Tooltip("보드 세로 셀 수")]
        [SerializeField] private int boardHeight = 10;

        [Tooltip("셀 하나의 월드 크기")]
        [SerializeField] private float tileSize = 4f;

        [Header("=== Terrain Types ===")]
        [Tooltip("장애물 셀 비율 (0~1)")]
        [Range(0f, 0.5f)]
        [SerializeField] private float obstacleRate = 0.15f;

        [Tooltip("위험 셀 비율 (0~1)")]
        [Range(0f, 0.3f)]
        [SerializeField] private float hazardRate = 0.05f;

        [Header("=== Core ===")]
        [Tooltip("보드 중앙 보호 반경 (셀 단위)")]
        [SerializeField] private int safeCenterRadius = 2;

        // Properties
        public int BoardWidth => boardWidth;
        public int BoardHeight => boardHeight;
        public float TileSize => tileSize;
        public float ObstacleRate => obstacleRate;
        public float HazardRate => hazardRate;
        public int SafeCenterRadius => safeCenterRadius;

        public override float GetMaxReach()
            => Mathf.Min(boardWidth, boardHeight) * tileSize * PathReachRatio * 0.5f;

        public override bool IsInsideMap(Vector3 offset)
            => Mathf.Abs(offset.x) <= boardWidth * tileSize * 0.5f
            && Mathf.Abs(offset.z) <= boardHeight * tileSize * 0.5f;

        public override float GetMapWidth() => boardWidth * tileSize;
        public override float GetMapHeight() => boardHeight * tileSize;
        public override float GetCoreRadius() => safeCenterRadius * tileSize;

        public override void DrawEditorGizmos(Vector3 center)
        {
#if UNITY_EDITOR
            Gizmos.color = new Color(0.8f, 0.6f, 0.2f, 0.15f);
            var size = new Vector3(boardWidth * tileSize, 0.1f, boardHeight * tileSize);
            Gizmos.DrawWireCube(center, size);

            // 그리드 라인
            Gizmos.color = new Color(0.8f, 0.6f, 0.2f, 0.05f);
            var halfW = boardWidth * tileSize * 0.5f;
            var halfH = boardHeight * tileSize * 0.5f;
            for (int x = 0; x <= boardWidth; x++)
            {
                var xPos = -halfW + x * tileSize;
                Gizmos.DrawLine(center + new Vector3(xPos, 0, -halfH), center + new Vector3(xPos, 0, halfH));
            }
            for (int z = 0; z <= boardHeight; z++)
            {
                var zPos = -halfH + z * tileSize;
                Gizmos.DrawLine(center + new Vector3(-halfW, 0, zPos), center + new Vector3(halfW, 0, zPos));
            }
#endif
        }
    }
}
