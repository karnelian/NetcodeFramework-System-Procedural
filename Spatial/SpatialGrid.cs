using UnityEngine;
using System.Collections.Generic;

namespace GenreFramework.Procedural
{
    /// <summary>
    /// 그리드 기반 공간 분할. 모듈 충돌 검사를 O(N) → O(1) 근사로 개선.
    /// 각 셀에 배치된 모듈 목록을 관리하여, 특정 영역의 모듈만 빠르게 조회.
    /// </summary>
    public class SpatialGrid
    {
        private readonly float _cellSize;
        private readonly Dictionary<Vector2Int, List<PlacedModule>> _cells = new();

        public SpatialGrid(float cellSize)
        {
            _cellSize = cellSize;
        }

        /// <summary>모듈을 공간 그리드에 등록</summary>
        public void Insert(PlacedModule module)
        {
            var min = WorldToGrid(module.WorldBounds.min);
            var max = WorldToGrid(module.WorldBounds.max);

            for (int x = min.x; x <= max.x; x++)
            {
                for (int z = min.y; z <= max.y; z++)
                {
                    var key = new Vector2Int(x, z);
                    if (!_cells.TryGetValue(key, out var list))
                    {
                        list = new List<PlacedModule>();
                        _cells[key] = list;
                    }
                    list.Add(module);
                }
            }
        }

        /// <summary>주어진 바운드와 겹치는 모듈 목록 조회</summary>
        public List<PlacedModule> Query(Bounds bounds)
        {
            var result = new List<PlacedModule>();
            var visited = new HashSet<int>(); // Instance ID로 중복 방지

            var min = WorldToGrid(bounds.min);
            var max = WorldToGrid(bounds.max);

            for (int x = min.x; x <= max.x; x++)
            {
                for (int z = min.y; z <= max.y; z++)
                {
                    if (!_cells.TryGetValue(new Vector2Int(x, z), out var list)) continue;
                    foreach (var module in list)
                    {
                        var id = module.Instance != null ? module.Instance.GetInstanceID() : module.GetHashCode();
                        if (visited.Add(id) && bounds.Intersects(module.WorldBounds))
                            result.Add(module);
                    }
                }
            }

            return result;
        }

        /// <summary>주어진 바운드와 특정 카테고리의 모듈이 겹치는지 확인</summary>
        public bool HasCollision(Bounds bounds, MapModuleCategory ignoreCategory)
        {
            var min = WorldToGrid(bounds.min);
            var max = WorldToGrid(bounds.max);

            for (int x = min.x; x <= max.x; x++)
            {
                for (int z = min.y; z <= max.y; z++)
                {
                    if (!_cells.TryGetValue(new Vector2Int(x, z), out var list)) continue;
                    foreach (var module in list)
                    {
                        if (module.Data.Category == ignoreCategory) continue;
                        if (bounds.Intersects(module.WorldBounds))
                            return true;
                    }
                }
            }
            return false;
        }

        /// <summary>모듈을 공간 그리드에서 제거</summary>
        public void Remove(PlacedModule module)
        {
            var min = WorldToGrid(module.WorldBounds.min);
            var max = WorldToGrid(module.WorldBounds.max);

            for (int x = min.x; x <= max.x; x++)
            {
                for (int z = min.y; z <= max.y; z++)
                {
                    var key = new Vector2Int(x, z);
                    if (_cells.TryGetValue(key, out var list))
                        list.RemoveAll(m => m.Instance == module.Instance);
                }
            }
        }

        /// <summary>전체 초기화</summary>
        public void Clear()
        {
            _cells.Clear();
        }

        private Vector2Int WorldToGrid(Vector3 worldPos) => new(
            Mathf.FloorToInt(worldPos.x / _cellSize),
            Mathf.FloorToInt(worldPos.z / _cellSize));
    }
}
