using UnityEngine;
using System;
using System.Collections.Generic;

namespace GenreFramework.Procedural
{
    /// <summary>
    /// Poisson Disk Sampling으로 균등 분포 포인트를 생성.
    /// Scatter/Cluster 전략에서 사용하여 밀도 편차를 줄인다.
    /// </summary>
    public static class PoissonDiskSampler
    {
        /// <summary>
        /// 2D 영역에서 최소 거리를 유지하는 포인트 집합을 생성한다.
        /// </summary>
        /// <param name="width">영역 너비</param>
        /// <param name="height">영역 높이</param>
        /// <param name="minDistance">포인트 간 최소 거리</param>
        /// <param name="rng">결정적 랜덤</param>
        /// <param name="maxAttempts">포인트당 후보 시도 횟수</param>
        /// <param name="center">영역 중심 오프셋</param>
        /// <returns>균등 분포된 포인트 목록</returns>
        public static List<Vector3> Sample(float width, float height, float minDistance,
            System.Random rng, int maxAttempts = 30, Vector3 center = default)
        {
            var cellSize = minDistance / Mathf.Sqrt(2f);
            var gridWidth = Mathf.CeilToInt(width / cellSize);
            var gridHeight = Mathf.CeilToInt(height / cellSize);
            var grid = new int[gridWidth * gridHeight];
            for (int i = 0; i < grid.Length; i++) grid[i] = -1;

            var points = new List<Vector3>();
            var activeList = new List<int>();

            var halfW = width * 0.5f;
            var halfH = height * 0.5f;

            // 첫 포인트
            var firstX = (float)(rng.NextDouble() * width);
            var firstZ = (float)(rng.NextDouble() * height);
            AddPoint(firstX, firstZ, points, grid, gridWidth, cellSize, activeList);

            while (activeList.Count > 0)
            {
                var activeIdx = rng.Next(activeList.Count);
                var pointIdx = activeList[activeIdx];
                var point = points[pointIdx];
                bool found = false;

                for (int attempt = 0; attempt < maxAttempts; attempt++)
                {
                    var angle = (float)(rng.NextDouble() * 2.0 * Math.PI);
                    var dist = minDistance + (float)(rng.NextDouble() * minDistance);

                    var newX = point.x + Mathf.Cos(angle) * dist;
                    var newZ = point.z + Mathf.Sin(angle) * dist;

                    if (newX < 0 || newX >= width || newZ < 0 || newZ >= height)
                        continue;

                    if (!HasNearbyPoint(newX, newZ, points, grid, gridWidth, gridHeight, cellSize, minDistance))
                    {
                        AddPoint(newX, newZ, points, grid, gridWidth, cellSize, activeList);
                        found = true;
                    }
                }

                if (!found)
                    activeList.RemoveAt(activeIdx);
            }

            // 좌표를 중심 기준으로 변환
            for (int i = 0; i < points.Count; i++)
            {
                var p = points[i];
                points[i] = new Vector3(p.x - halfW + center.x, center.y, p.z - halfH + center.z);
            }

            return points;
        }

        /// <summary>
        /// 원형 영역에서 Poisson Disk Sampling
        /// </summary>
        public static List<Vector3> SampleCircle(float radius, float minDistance,
            System.Random rng, int maxAttempts = 30, Vector3 center = default)
        {
            var diameter = radius * 2f;
            var allPoints = Sample(diameter, diameter, minDistance, rng, maxAttempts, center: Vector3.zero);

            var result = new List<Vector3>();
            foreach (var p in allPoints)
            {
                if (new Vector2(p.x, p.z).magnitude <= radius)
                    result.Add(new Vector3(p.x + center.x, center.y, p.z + center.z));
            }
            return result;
        }

        private static void AddPoint(float x, float z, List<Vector3> points,
            int[] grid, int gridWidth, float cellSize, List<int> activeList)
        {
            var idx = points.Count;
            points.Add(new Vector3(x, 0f, z));
            activeList.Add(idx);

            var gx = Mathf.FloorToInt(x / cellSize);
            var gz = Mathf.FloorToInt(z / cellSize);
            if (gx >= 0 && gx < gridWidth && gz >= 0 && gz < grid.Length / gridWidth)
                grid[gz * gridWidth + gx] = idx;
        }

        private static bool HasNearbyPoint(float x, float z, List<Vector3> points,
            int[] grid, int gridWidth, int gridHeight, float cellSize, float minDistance)
        {
            var gx = Mathf.FloorToInt(x / cellSize);
            var gz = Mathf.FloorToInt(z / cellSize);
            var minDistSq = minDistance * minDistance;

            for (int dx = -2; dx <= 2; dx++)
            {
                for (int dz = -2; dz <= 2; dz++)
                {
                    var nx = gx + dx;
                    var nz = gz + dz;
                    if (nx < 0 || nx >= gridWidth || nz < 0 || nz >= gridHeight) continue;

                    var idx = grid[nz * gridWidth + nx];
                    if (idx < 0) continue;

                    var p = points[idx];
                    var distSq = (p.x - x) * (p.x - x) + (p.z - z) * (p.z - z);
                    if (distSq < minDistSq) return true;
                }
            }
            return false;
        }
    }
}
