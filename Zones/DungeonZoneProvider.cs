using UnityEngine;
using System.Collections.Generic;

namespace GenreFramework.Procedural
{
    /// <summary>
    /// Dungeon 맵 Zone 판정.
    /// Room(Center) / Corridor(Inner) / RoomEdge(Edge) / Void
    /// </summary>
    public class DungeonZoneProvider : IZoneProvider
    {
        private readonly List<RectInt> _rooms;
        private readonly HashSet<Vector2Int> _corridorCells;
        private readonly HashSet<Vector2Int> _roomCells;
        private readonly float _halfWidth;
        private readonly float _halfHeight;
        private readonly float _cellSize;

        public DungeonZoneProvider(List<RectInt> rooms, HashSet<Vector2Int> corridorCells,
            float mapWidth, float mapHeight, float cellSize = 2f)
        {
            _rooms = rooms;
            _corridorCells = corridorCells;
            _halfWidth = mapWidth * 0.5f;
            _halfHeight = mapHeight * 0.5f;
            _cellSize = cellSize;

            _roomCells = new HashSet<Vector2Int>();
            foreach (var room in rooms)
            {
                for (int x = room.x; x < room.x + room.width; x++)
                    for (int y = room.y; y < room.y + room.height; y++)
                        _roomCells.Add(new Vector2Int(x, y));
            }
        }

        public MapZone GetZone(Vector3 worldPos, Vector3 mapCenter)
        {
            var offset = worldPos - mapCenter;
            // 그리드 좌표로 변환 (맵 중앙이 그리드 중앙)
            var gx = Mathf.RoundToInt(offset.x / _cellSize + _halfWidth / _cellSize);
            var gz = Mathf.RoundToInt(offset.z / _cellSize + _halfHeight / _cellSize);
            var gridPos = new Vector2Int(gx, gz);

            if (_roomCells.Contains(gridPos)) return MapZone.Center;
            if (_corridorCells.Contains(gridPos)) return MapZone.Inner;
            return MapZone.Edge; // Void / 벽 영역
        }

        public bool IsInsideMap(Vector3 worldPos, Vector3 mapCenter)
        {
            var offset = worldPos - mapCenter;
            return Mathf.Abs(offset.x) <= _halfWidth
                && Mathf.Abs(offset.z) <= _halfHeight;
        }

        /// <summary>그리드 좌표가 방 또는 복도인지 확인</summary>
        public bool IsWalkable(Vector2Int gridPos)
            => _roomCells.Contains(gridPos) || _corridorCells.Contains(gridPos);
    }
}
