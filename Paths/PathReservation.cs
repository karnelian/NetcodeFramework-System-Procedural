using UnityEngine;
using System.Collections.Generic;

namespace GenreFramework.Procedural
{
    /// <summary>
    /// 중앙→외곽 방사형 경로 셀을 예약하여 장애물 배치를 금지한다.
    /// Ground 타일 후, Obstacle 배치 전에 Reserve() 호출.
    /// </summary>
    public class PathReservation
    {
        private readonly HashSet<Vector2Int> _pathCells = new();
        private readonly List<Vector3> _pathDirections = new();

        public IReadOnlyCollection<Vector2Int> PathCells => _pathCells;
        public IReadOnlyList<Vector3> PathDirections => _pathDirections;

        /// <summary>중앙에서 방사형 경로를 생성한다.</summary>
        public void Reserve(MapGeneratorSettings settings, Vector3 center, int pathCount = 4, int pathWidth = 3)
        {
            _pathCells.Clear();
            _pathDirections.Clear();

            var cell = settings.CellSize;
            var reach = settings.GetMaxReach() / MapGeneratorSettings.PathReachRatio;
            var gridReach = Mathf.CeilToInt(reach / cell);
            var halfWidth = pathWidth / 2;

            for (int p = 0; p < pathCount; p++)
            {
                var angle = (2f * Mathf.PI / pathCount) * p;
                var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                _pathDirections.Add(dir);

                var perp = new Vector3(-dir.z, 0f, dir.x);

                for (int d = 0; d <= gridReach; d++)
                {
                    for (int w = -halfWidth; w <= halfWidth; w++)
                    {
                        var worldPos = center + dir * (d * cell) + perp * (w * cell);
                        var gx = Mathf.RoundToInt((worldPos.x - center.x) / cell);
                        var gz = Mathf.RoundToInt((worldPos.z - center.z) / cell);
                        var offset = new Vector3(gx * cell, 0f, gz * cell);

                        if (settings.IsInsideMap(offset))
                            _pathCells.Add(new Vector2Int(gx, gz));
                    }
                }
            }
        }

        /// <summary>외부에서 경로 셀을 직접 등록 (Lane 등)</summary>
        public void AddPathCells(HashSet<Vector2Int> cells)
        {
            foreach (var cell in cells)
                _pathCells.Add(cell);
        }

        /// <summary>해당 그리드 셀이 경로인지 확인</summary>
        public bool IsPathCell(Vector2Int gridPos) => _pathCells.Contains(gridPos);

        /// <summary>월드 좌표가 경로 위인지 확인</summary>
        public bool IsOnPath(Vector3 worldPos, Vector3 center, float cellSize)
        {
            var gx = Mathf.RoundToInt((worldPos.x - center.x) / cellSize);
            var gz = Mathf.RoundToInt((worldPos.z - center.z) / cellSize);
            return _pathCells.Contains(new Vector2Int(gx, gz));
        }

        /// <summary>월드 좌표에서 가장 가까운 경로 방향</summary>
        public Vector3 GetNearestPathDirection(Vector3 worldPos, Vector3 center)
        {
            var toPos = (worldPos - center).normalized;
            toPos.y = 0f;

            var bestDir = Vector3.forward;
            var bestDot = float.MinValue;
            foreach (var dir in _pathDirections)
            {
                var dot = Vector3.Dot(toPos, dir);
                if (dot > bestDot) { bestDot = dot; bestDir = dir; }
            }
            return bestDir;
        }
    }
}
