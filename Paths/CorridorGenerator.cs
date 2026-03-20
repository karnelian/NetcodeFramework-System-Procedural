using UnityEngine;
using System;
using System.Collections.Generic;

namespace GenreFramework.Procedural
{
    /// <summary>
    /// 방과 방을 L자 복도로 연결한다.
    /// BSP 형제 쌍을 기반으로 연결성 보장.
    /// </summary>
    public static class CorridorGenerator
    {
        /// <summary>복도 = 셀 좌표 리스트</summary>
        public struct Corridor
        {
            public List<Vector2Int> Cells;
            public RectInt RoomA;
            public RectInt RoomB;
        }

        /// <summary>BSP 형제 쌍으로 복도를 생성한다</summary>
        public static List<Corridor> Generate(List<(RectInt, RectInt)> siblingPairs,
            int corridorWidth, float extraRate, List<RectInt> allRooms, System.Random rng)
        {
            var corridors = new List<Corridor>();

            // BSP 형제 쌍 연결 (MST 대체 — BSP 구조가 이미 연결성 보장)
            foreach (var (a, b) in siblingPairs)
            {
                corridors.Add(CreateLCorridor(a, b, corridorWidth));
            }

            // 추가 루프
            if (extraRate > 0 && allRooms.Count > 2)
            {
                var extraCount = Mathf.Max(1, Mathf.RoundToInt(allRooms.Count * extraRate));
                for (int i = 0; i < extraCount; i++)
                {
                    var idxA = rng.Next(allRooms.Count);
                    var idxB = rng.Next(allRooms.Count);
                    if (idxA == idxB) continue;
                    corridors.Add(CreateLCorridor(allRooms[idxA], allRooms[idxB], corridorWidth));
                }
            }

            return corridors;
        }

        /// <summary>두 방 중심을 L자로 연결하는 복도 셀 생성</summary>
        private static Corridor CreateLCorridor(RectInt a, RectInt b, int width)
        {
            var cells = new List<Vector2Int>();
            var centerA = new Vector2Int(a.x + a.width / 2, a.y + a.height / 2);
            var centerB = new Vector2Int(b.x + b.width / 2, b.y + b.height / 2);

            var halfW = width / 2;

            // 가로 먼저, 세로 나중 (L자)
            int startX = Mathf.Min(centerA.x, centerB.x);
            int endX = Mathf.Max(centerA.x, centerB.x);
            for (int x = startX; x <= endX; x++)
            {
                for (int w = -halfW; w <= halfW; w++)
                    cells.Add(new Vector2Int(x, centerA.y + w));
            }

            // 세로
            int startY = Mathf.Min(centerA.y, centerB.y);
            int endY = Mathf.Max(centerA.y, centerB.y);
            for (int y = startY; y <= endY; y++)
            {
                for (int w = -halfW; w <= halfW; w++)
                    cells.Add(new Vector2Int(centerB.x + w, y));
            }

            return new Corridor { Cells = cells, RoomA = a, RoomB = b };
        }

        /// <summary>모든 복도 셀을 HashSet으로 반환</summary>
        public static HashSet<Vector2Int> GetAllCorridorCells(List<Corridor> corridors)
        {
            var cells = new HashSet<Vector2Int>();
            foreach (var c in corridors)
                foreach (var cell in c.Cells)
                    cells.Add(cell);
            return cells;
        }
    }
}
